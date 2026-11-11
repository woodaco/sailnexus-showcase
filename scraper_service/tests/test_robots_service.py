"""Tests for RobotsService - robots.txt checking and crawl delay."""

import pytest
import os
import sys
from unittest.mock import Mock, AsyncMock, patch

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from engines.robots_service import RobotsService


class TestRobotsServiceInit:
    def test_default_respects_robots(self):
        rs = RobotsService()
        assert rs.respect_robots_txt is True

    def test_can_disable(self):
        rs = RobotsService(respect_robots_txt=False)
        assert rs.respect_robots_txt is False


class TestRobotsServiceIsUrlAllowed:
    @pytest.mark.asyncio
    async def test_allowed_when_disabled(self):
        rs = RobotsService(respect_robots_txt=False)
        result = await rs.is_url_allowed("http://example.com/blocked")
        assert result is True

    @pytest.mark.asyncio
    async def test_allowed_when_no_service(self):
        rs = RobotsService(respect_robots_txt=True)
        rs._robots_txt_service = None
        # With no ROBOTS_TXT_AVAILABLE, service property returns None
        with patch("engines.robots_service.ROBOTS_TXT_AVAILABLE", False):
            result = await rs.is_url_allowed("http://example.com/page")
        assert result is True

    @pytest.mark.asyncio
    async def test_allowed_url(self):
        mock_service = AsyncMock()
        mock_result = Mock(is_allowed=True, reason="")
        mock_service.is_url_allowed = AsyncMock(return_value=mock_result)

        rs = RobotsService(respect_robots_txt=True)
        rs._robots_txt_service = mock_service

        with patch("engines.robots_service.ROBOTS_TXT_AVAILABLE", True):
            result = await rs.is_url_allowed("http://example.com/ok")
        assert result is True

    @pytest.mark.asyncio
    async def test_blocked_url(self):
        mock_service = AsyncMock()
        mock_result = Mock(is_allowed=False, reason="Disallowed by robots.txt")
        mock_service.is_url_allowed = AsyncMock(return_value=mock_result)

        rs = RobotsService(respect_robots_txt=True)
        rs._robots_txt_service = mock_service

        with patch("engines.robots_service.ROBOTS_TXT_AVAILABLE", True):
            result = await rs.is_url_allowed("http://example.com/blocked")
        assert result is False

    @pytest.mark.asyncio
    async def test_error_defaults_to_allowed(self):
        mock_service = AsyncMock()
        mock_service.is_url_allowed = AsyncMock(side_effect=Exception("Network error"))

        rs = RobotsService(respect_robots_txt=True)
        rs._robots_txt_service = mock_service

        with patch("engines.robots_service.ROBOTS_TXT_AVAILABLE", True):
            result = await rs.is_url_allowed("http://example.com/page")
        assert result is True


class TestRobotsServiceCrawlDelay:
    @pytest.mark.asyncio
    async def test_no_delay_when_disabled(self):
        rs = RobotsService(respect_robots_txt=False)
        result = await rs.get_crawl_delay("http://example.com")
        assert result is None

    @pytest.mark.asyncio
    async def test_returns_delay(self):
        mock_service = AsyncMock()
        mock_service.get_crawl_delay = AsyncMock(return_value=2.5)

        rs = RobotsService(respect_robots_txt=True)
        rs._robots_txt_service = mock_service

        with patch("engines.robots_service.ROBOTS_TXT_AVAILABLE", True):
            result = await rs.get_crawl_delay("http://example.com")
        assert result == 2.5

    @pytest.mark.asyncio
    async def test_error_returns_none(self):
        mock_service = AsyncMock()
        mock_service.get_crawl_delay = AsyncMock(side_effect=Exception("fail"))

        rs = RobotsService(respect_robots_txt=True)
        rs._robots_txt_service = mock_service

        with patch("engines.robots_service.ROBOTS_TXT_AVAILABLE", True):
            result = await rs.get_crawl_delay("http://example.com")
        assert result is None


class TestRobotsServiceConfigureUrlDiscovery:
    def test_configures_discovery(self):
        mock_discovery = Mock()
        rs = RobotsService(respect_robots_txt=True)
        rs.configure_url_discovery(mock_discovery)
        mock_discovery.set_respect_robots_txt.assert_called_once_with(True)

    def test_noop_when_disabled(self):
        mock_discovery = Mock()
        rs = RobotsService(respect_robots_txt=False)
        rs.configure_url_discovery(mock_discovery)
        mock_discovery.set_respect_robots_txt.assert_not_called()

    def test_noop_when_none(self):
        rs = RobotsService(respect_robots_txt=True)
        rs.configure_url_discovery(None)  # Should not raise
