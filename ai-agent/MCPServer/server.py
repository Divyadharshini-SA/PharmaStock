"""
PharmaStock MCP Server (Model Context Protocol - stdio JSON-RPC 2.0)
Exposes two REST-backed MCP tools:
  1. get_expiring_medicines
  2. get_low_stock_medicines

Enforces RBAC permission validation (Admin / Pharmacist only) before querying
PharmaStock.ApiGateway -> StockService.
"""

from __future__ import annotations

import json
import os
import sys
import urllib.error
import urllib.request
from typing import Any, Dict

ALLOWED_ROLES = {"Admin", "Pharmacist"}


def _validate_permissions(caller_role: str, bearer_token: str | None) -> None:
    if caller_role not in ALLOWED_ROLES:
        raise PermissionError(
            f"Access denied for role '{caller_role}'. Only Admin or Pharmacist may invoke inventory MCP tools."
        )
    if not bearer_token:
        raise PermissionError("Missing PHARMASTOCK_API_TOKEN (JWT Bearer token) for REST backend authentication.")


def _http_get_json(path: str, bearer_token: str) -> Any:
    base_url = os.getenv("PHARMASTOCK_GATEWAY_URL", "http://localhost:5100").rstrip("/")
    url = f"{base_url}{path}"
    req = urllib.request.Request(
        url,
        headers={
            "Authorization": f"Bearer {bearer_token}",
            "Accept": "application/json",
        },
        method="GET",
    )
    with urllib.request.urlopen(req, timeout=10) as resp:
        return json.loads(resp.read().decode("utf-8"))


def get_expiring_medicines(days: int = 30, caller_role: str | None = None, token: str | None = None) -> dict[str, Any]:
    role = caller_role or os.getenv("PHARMASTOCK_USER_ROLE", "")
    jwt = token or os.getenv("PHARMASTOCK_API_TOKEN")
    _validate_permissions(role, jwt)

    window = max(1, min(int(days), 365))
    items = _http_get_json(f"/gateway/stock/expiring?days={window}", jwt or "")
    # Responsible AI data minimization: return operational fields only
    return {
        "daysWindow": window,
        "count": len(items),
        "medicines": [
            {
                "medicineId": i.get("medicineId"),
                "medicineName": i.get("medicineName"),
                "batchNumber": i.get("batchNumber"),
                "expiryDate": i.get("expiryDate"),
                "availableQuantity": i.get("availableQuantity"),
                "bucket": i.get("bucket"),
            }
            for i in items
        ],
    }


def get_low_stock_medicines(caller_role: str | None = None, token: str | None = None) -> dict[str, Any]:
    role = caller_role or os.getenv("PHARMASTOCK_USER_ROLE", "")
    jwt = token or os.getenv("PHARMASTOCK_API_TOKEN")
    _validate_permissions(role, jwt)

    items = _http_get_json("/gateway/stock/low-stock", jwt or "")
    return {
        "count": len(items),
        "recommendations": [
            {
                "medicineId": i.get("medicineId"),
                "medicineName": i.get("medicineName"),
                "sku": i.get("sku"),
                "availableStock": i.get("availableStock"),
                "reorderLevel": i.get("reorderLevel"),
                "suggestedQuantity": i.get("suggestedQuantity"),
                "hasActivePurchaseOrder": i.get("hasActivePurchaseOrder"),
                "requiresUserConfirmationToOrder": True,
            }
            for i in items
        ],
    }


TOOLS_METADATA = [
    {
        "name": "get_expiring_medicines",
        "description": "Retrieve medicines expiring within the specified day window (default 30 days) from PharmaStock.",
        "inputSchema": {
            "type": "object",
            "properties": {"days": {"type": "integer", "minimum": 1, "maximum": 365, "default": 30}},
        },
    },
    {
        "name": "get_low_stock_medicines",
        "description": "Retrieve low-stock medicines below reorder level and compute suggested reorder quantities.",
        "inputSchema": {"type": "object", "properties": {}},
    },
]


def handle_mcp_request(request: Dict[str, Any]) -> Dict[str, Any]:
    req_id = request.get("id")
    method = request.get("method")
    params = request.get("params") or {}

    if method == "initialize":
        return {
            "jsonrpc": "2.0",
            "id": req_id,
            "result": {"protocolVersion": "2024-11-05", "capabilities": {"tools": {}}, "serverInfo": {"name": "pharmastock-mcp", "version": "1.0.0"}},
        }

    if method == "tools/list":
        return {"jsonrpc": "2.0", "id": req_id, "result": {"tools": TOOLS_METADATA}}

    if method == "tools/call":
        name = params.get("name")
        args = params.get("arguments") or {}
        try:
            if name == "get_expiring_medicines":
                data = get_expiring_medicines(days=args.get("days", 30))
            elif name == "get_low_stock_medicines":
                data = get_low_stock_medicines()
            else:
                return {"jsonrpc": "2.0", "id": req_id, "error": {"code": -32601, "message": f"Unknown tool: {name}"}}

            return {
                "jsonrpc": "2.0",
                "id": req_id,
                "result": {"content": [{"type": "text", "text": json.dumps(data, indent=2)}]},
            }
        except (PermissionError, urllib.error.URLError) as exc:
            return {"jsonrpc": "2.0", "id": req_id, "error": {"code": -32001, "message": str(exc)}}

    return {"jsonrpc": "2.0", "id": req_id, "error": {"code": -32601, "message": f"Unsupported method: {method}"}}


def main() -> None:
    for line in sys.stdin:
        line = line.strip()
        if not line:
            continue
        req = json.loads(line)
        resp = handle_mcp_request(req)
        sys.stdout.write(json.dumps(resp) + "\n")
        sys.stdout.flush()


if __name__ == "__main__":
    main()
