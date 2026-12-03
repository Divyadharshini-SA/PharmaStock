"""
PharmaStock RAG Retriever
Supports Azure AI Search (when configured via environment variables)
and a zero-dependency local TF-IDF cosine-similarity vector index over ai-agent/RAG/documents/*.md.
"""

from __future__ import annotations

import math
import os
import re
from collections import Counter
from dataclasses import dataclass
from pathlib import Path
from typing import List


@dataclass
class DocumentChunk:
    source: str
    content: str
    vector: dict[str, float]


def _tokenize(text: str) -> List[str]:
    return re.findall(r"[a-z0-9]+", text.lower())


class LocalRagIndex:
    def __init__(self, docs_dir: Path | None = None) -> None:
        self.docs_dir = docs_dir or (Path(__file__).resolve().parent / "documents")
        self.chunks: List[DocumentChunk] = []
        self.idf: dict[str, float] = {}
        self._build_index()

    def _build_index(self) -> None:
        raw_docs: list[tuple[str, str]] = []
        if not self.docs_dir.exists():
            return

        for md_file in sorted(self.docs_dir.glob("*.md")):
            text = md_file.read_text(encoding="utf-8")
            for section in re.split(r"\n(?=## )", text):
                cleaned = section.strip()
                if cleaned:
                    raw_docs.append((md_file.name, cleaned))

        doc_freq: Counter[str] = Counter()
        tokenized = []
        for source, content in raw_docs:
            tokens = _tokenize(content)
            tokenized.append((source, content, tokens))
            for term in set(tokens):
                doc_freq[term] += 1

        total_docs = max(len(tokenized), 1)
        self.idf = {
            term: math.log((1 + total_docs) / (1 + df)) + 1.0
            for term, df in doc_freq.items()
        }

        for source, content, tokens in tokenized:
            tf = Counter(tokens)
            vec = {t: (count / max(len(tokens), 1)) * self.idf.get(t, 1.0) for t, count in tf.items()}
            self.chunks.append(DocumentChunk(source=source, content=content, vector=vec))

    def search(self, query: str, top_k: int = 3) -> List[DocumentChunk]:
        q_tokens = _tokenize(query)
        q_tf = Counter(q_tokens)
        q_vec = {t: (c / max(len(q_tokens), 1)) * self.idf.get(t, 1.0) for t, c in q_tf.items()}

        scored: list[tuple[float, DocumentChunk]] = []
        for chunk in self.chunks:
            score = self._cosine_similarity(q_vec, chunk.vector)
            if score > 0:
                scored.append((score, chunk))

        scored.sort(key=lambda pair: pair[0], reverse=True)
        return [chunk for _, chunk in scored[:top_k]]

    @staticmethod
    def _cosine_similarity(a: dict[str, float], b: dict[str, float]) -> float:
        dot = sum(val * b.get(k, 0.0) for k, val in a.items())
        norm_a = math.sqrt(sum(v * v for v in a.values()))
        norm_b = math.sqrt(sum(v * v for v in b.values()))
        if norm_a == 0 or norm_b == 0:
            return 0.0
        return dot / (norm_a * norm_b)


def retrieve_policy_context(query: str, top_k: int = 3) -> list[dict[str, str]]:
    """
    Retrieves grounded policy snippets from Azure AI Search (if configured)
    or the local TF-IDF vector index.
    """
    search_endpoint = os.getenv("AZURE_AI_SEARCH_ENDPOINT")
    search_index = os.getenv("AZURE_AI_SEARCH_INDEX", "pharmastock-docs")
    if search_endpoint and os.getenv("AZURE_AI_SEARCH_KEY"):
        # Azure AI Search REST hook when deployed
        import json
        import urllib.request

        url = f"{search_endpoint.rstrip('/')}/indexes/{search_index}/docs/search?api-version=2023-11-01"
        req = urllib.request.Request(
            url,
            data=json.dumps({"search": query, "top": top_k}).encode("utf-8"),
            headers={
                "Content-Type": "application/json",
                "api-key": os.environ["AZURE_AI_SEARCH_KEY"],
            },
            method="POST",
        )
        with urllib.request.urlopen(req, timeout=10) as resp:
            payload = json.loads(resp.read().decode("utf-8"))
            return [
                {"source": d.get("source", "azure-ai-search"), "content": d.get("content", "")}
                for d in payload.get("value", [])
            ]

    index = LocalRagIndex()
    return [{"source": c.source, "content": c.content} for c in index.search(query, top_k=top_k)]


if __name__ == "__main__":
    hits = retrieve_policy_context("Which medicines expire this month and what should we reorder?")
    for h in hits:
        print(f"[{h['source']}]\n{h['content']}\n---")
