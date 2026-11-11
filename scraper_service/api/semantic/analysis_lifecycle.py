"""Analysis-lifecycle endpoints carved out of semantic_api.py.

Sub-router carries no prefix; orchestrator mounts it at /api/v1/analysis
under the analysis_lifecycle tag.
"""
from fastapi import APIRouter, HTTPException
from ._shared import logger, _analysis_progress, _running_analyses

analysis_router = APIRouter()

@analysis_router.post("/cancel")
async def cancel_analysis(request: dict):
    """Cancel a running analysis by ID"""
    analysis_id = request.get("analysisId")
    if not analysis_id:
        raise HTTPException(status_code=400, detail="analysisId is required")

    if analysis_id in _running_analyses:
        task = _running_analyses[analysis_id]
        task.cancel()
        _analysis_progress[analysis_id] = {"stage": "cancelled", "percent": 0, "message": "Analysis cancelled by user"}
        del _running_analyses[analysis_id]
        logger.info(f"Analysis {analysis_id} cancelled by user")
        return {"success": True, "message": f"Analysis {analysis_id} cancelled"}

    return {"success": False, "message": f"Analysis {analysis_id} not found or already completed"}


@analysis_router.get("/{analysis_id}/progress")
async def get_analysis_progress(analysis_id: str):
    """Get progress of a running or recently completed analysis"""
    if analysis_id in _analysis_progress:
        return _analysis_progress[analysis_id]
    return {"stage": "unknown", "percent": 0, "message": "Analysis not found"}

