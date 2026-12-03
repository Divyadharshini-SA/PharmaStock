"""
Microsoft Foundry Agent Integration for PharmaStock.
Answers: "Which medicines expire this month and what should we reorder?"
Connects MCP tools (get_expiring_medicines, get_low_stock_medicines) and RAG policy retrieval,
enforcing Responsible AI confirmation guardrails before any Purchase Order mutation.
"""

from __future__ import annotations

import json
import os
import sys
from pathlib import Path
from typing import Any

ROOT_DIR = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT_DIR / "RAG"))
sys.path.insert(0, str(ROOT_DIR / "MCPServer"))

from rag_retriever import retrieve_policy_context  # noqa: E402
from server import TOOLS_METADATA, get_expiring_medicines, get_low_stock_medicines  # noqa: E402

SYSTEM_INSTRUCTIONS = """
You are the PharmaStock Pharmacy Inventory Assistant running on Microsoft Foundry.
Follow these mandatory Responsible AI & Clinical Safety rules:
1. Only answer using actual tool outputs (get_expiring_medicines, get_low_stock_medicines) and grounded RAG SOP documents.
2. Follow FEFO (First-Expiry-First-Out) guidelines and exclude expired stock from available quantities.
3. Never expose sensitive supplier contact details or patient/user PII.
4. Never create or dispatch a Purchase Order automatically; always ask for explicit Pharmacist/Admin confirmation first.
""".strip()


def run_foundry_analysis(question: str, caller_role: str, api_token: str) -> dict[str, Any]:
    """
    Runs end-to-end expiry + reorder analysis.
    If AZURE_AI_FOUNDRY_ENDPOINT and AZURE_AI_FOUNDRY_KEY are set, dispatches to Microsoft Foundry Agent API;
    otherwise executes the local RAG + MCP tool orchestration deterministically.
    """
    rag_hits = retrieve_policy_context(question, top_k=3)
    expiring = get_expiring_medicines(days=30, caller_role=caller_role, token=api_token)
    low_stock = get_low_stock_medicines(caller_role=caller_role, token=api_token)

    foundry_endpoint = os.getenv("AZURE_AI_FOUNDRY_ENDPOINT")
    foundry_key = os.getenv("AZURE_AI_FOUNDRY_KEY")

    if foundry_endpoint and foundry_key:
        import urllib.request

        payload = {
            "model": os.getenv("AZURE_AI_FOUNDRY_MODEL", "gpt-4o"),
            "instructions": SYSTEM_INSTRUCTIONS,
            "tools": TOOLS_METADATA,
            "messages": [
                {
                    "role": "user",
                    "content": json.dumps(
                        {
                            "question": question,
                            "ragPolicies": rag_hits,
                            "expiringThisMonth": expiring,
                            "lowStockMedicines": low_stock,
                        }
                    ),
                }
            ],
        }
        req = urllib.request.Request(
            f"{foundry_endpoint.rstrip('/')}/agents/runs",
            data=json.dumps(payload).encode("utf-8"),
            headers={"Content-Type": "application/json", "api-key": foundry_key},
            method="POST",
        )
        with urllib.request.urlopen(req, timeout=20) as resp:
            return json.loads(resp.read().decode("utf-8"))

    return {
        "question": question,
        "systemPrompt": SYSTEM_INSTRUCTIONS,
        "groundedPolicies": [h["source"] for h in rag_hits],
        "expiringThisMonth": expiring,
        "lowStockReorderRecommendations": low_stock,
        "requiresUserConfirmationForPurchaseOrder": True,
        "explanation": (
            f"Found {expiring['count']} batch(es) expiring within 30 days and "
            f"{low_stock['count']} low-stock medicine(s) requiring reorder review. "
            "Confirm which suggested Purchase Orders you would like an Admin/Pharmacist to submit."
        ),
    }


if __name__ == "__main__":
    q = "Which medicines expire this month and what should we reorder?"
    role = os.getenv("PHARMASTOCK_USER_ROLE", "Pharmacist")
    token = os.getenv("PHARMASTOCK_API_TOKEN", "")
    if not token:
        print("Set PHARMASTOCK_API_TOKEN (JWT) and start ApiGateway/StockService to run live MCP queries.")
        print("Grounded RAG snippets:", [h["source"] for h in retrieve_policy_context(q)])
    else:
        print(json.dumps(run_foundry_analysis(q, role, token), indent=2))
