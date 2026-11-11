"""Cross-language route parity for the Python→.NET cancel-acknowledge callback.

FIND-004: the Python scraper posts the cancel acknowledgement to a route that
did not exist, so cancelled runs sat in ``Cancelling`` until stale-run cleanup
kicked in. The constant ``CallbackEndpoints.ACKNOWLEDGE_CANCEL`` and the ASP.NET
handler in ``Controllers/Scrapers/ScraperLifecycleController.cs`` must agree.

This test parses the controller (class-level ``[Route]`` + the
``[HttpPost]`` on the acknowledge-cancel action) and asserts the two describe
the same path, segment for segment. Parameter names / constraints differ by
convention (``{run_id}`` vs ``{runId:int}``) so segments that are pure
placeholders normalize to a single token; static segments must match exactly.
"""

import os
import re
import sys
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from constants.callback_endpoints import CallbackEndpoints

_REPO_ROOT = Path(__file__).resolve().parents[2]
_CONTROLLER = _REPO_ROOT / "Controllers" / "Scrapers" / "ScraperLifecycleController.cs"


def _segments(template: str) -> list[str]:
    """Split a route template into segments; pure placeholders -> ``{param}``."""
    out: list[str] = []
    for seg in template.strip("/").split("/"):
        if not seg:
            continue
        if re.fullmatch(r"\{[^}]+\}", seg):
            out.append("{param}")
        else:
            # Drop any trailing ``:constraint`` (e.g. ``{runId:int}`` handled
            # above; a static segment never carries one, but be defensive).
            out.append(re.sub(r":\w+$", "", seg))
    return out


def _controller_acknowledge_cancel_route() -> str:
    """Reconstruct the acknowledge-cancel route from the C# controller source."""
    text = _CONTROLLER.read_text(encoding="utf-8")

    class_route = re.search(r'\[Route\("([^"]+)"\)\]', text)
    assert class_route, "class-level [Route] template not found in ScraperLifecycleController.cs"

    # The acknowledge-cancel action's [HttpPost] — the only occurrence of the
    # literal in the controller.
    action = re.search(
        r'\[HttpPost\("([^"]*acknowledge-cancel[^"]*)"\)\]', text
    )
    assert action, "acknowledge-cancel [HttpPost] template not found in ScraperLifecycleController.cs"

    return class_route.group(1).strip("/") + "/" + action.group(1).strip("/")


def test_acknowledge_cancel_endpoint_matches_controller_route():
    py_route = CallbackEndpoints.ACKNOWLEDGE_CANCEL
    cs_route = _controller_acknowledge_cancel_route()

    assert _segments(py_route) == _segments(cs_route), (
        f"ACKNOWLEDGE_CANCEL {py_route!r} does not match the controller route "
        f"{cs_route!r} (normalized: {_segments(py_route)} vs {_segments(cs_route)})"
    )
