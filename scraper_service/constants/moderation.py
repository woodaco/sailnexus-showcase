"""
Single source of truth for moderation decision strings.
"""


class ModerationDecision:
    APPROVED = "approved"
    REJECTED = "rejected"
    CORRECTED = "corrected"
    PENDING = "pending"
    FLAGGED = "flagged"
    QUARANTINED = "quarantined"
