"""
Strict Python -> .NET writeback callback clients.

Every write into a .NET-owned table that originates in Python flows through
a module in this package, with a Pydantic contract that mirrors the .NET
FluentValidation validator on the receiving end.
"""

from .semantic_analysis_writer import (
    SemanticAnalysisWriteRequest,
    SemanticAnalysisWriter,
)

__all__ = [
    "SemanticAnalysisWriteRequest",
    "SemanticAnalysisWriter",
]
