"""
VirtualScrollConfig class from models.py
"""
from pydantic import BaseModel


class VirtualScrollConfig(BaseModel):
    """Virtual scrolling configuration for dynamic content"""
    enabled: bool = True
    container_selector: str = "body"
    scroll_count: int = 10
    scroll_by: str = "viewport"  # viewport, window_height, element, pixels
    wait_after_scroll: float = 1.0
    check_interval: float = 0.5
    timeout: int = 30
    auto_merge_content: bool = True
    merge_method: str = "append"  # append, replace, smart_merge