"""Tests that contextvars are properly reset between page fetches."""
from extraction.debug_capture import get_pipeline_capture, _capture_var
from extraction.dom_capture import get_dom_capture, reset_dom_capture

def test_pipeline_capture_reset():
    capture = get_pipeline_capture()
    capture.start_capture(1, 1, "http://example.com/boat1")
    capture.record_stage("url_input", input_data={"url": "boat1"})
    assert len(capture.stages) >= 1
    _capture_var.set(None)
    fresh = get_pipeline_capture()
    assert len(fresh.stages) == 0

def test_dom_capture_reset():
    dc = get_dom_capture()
    dc.full_html = "<html>test</html>"
    reset_dom_capture()
    fresh = get_dom_capture()
    assert fresh.full_html == ""
