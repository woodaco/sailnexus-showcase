"""
Standardized API Response model for consistent response format across the Python service.
Matches the C# ApiResponse<T> structure for compatibility.
"""
from typing import TypeVar, Optional, Any, Dict
from datetime import datetime
from pydantic import BaseModel, ConfigDict, Field


T = TypeVar('T')


class ApiError(BaseModel):
    """Error details for API responses"""
    code: str = ""
    message: str = ""
    details: Optional[Any] = None
    trace_id: Optional[str] = Field(default=None, alias="traceId")

    model_config = ConfigDict(populate_by_name=True)


class PaginationMetadata(BaseModel):
    """Pagination metadata"""
    page: int = 1
    page_size: int = Field(default=20, alias="pageSize")
    total_pages: int = Field(default=1, alias="totalPages")
    total_count: int = Field(default=0, alias="totalCount")
    has_next: bool = Field(default=False, alias="hasNext")
    has_previous: bool = Field(default=False, alias="hasPrevious")

    model_config = ConfigDict(populate_by_name=True)


class TimingMetadata(BaseModel):
    """Timing metadata for performance monitoring"""
    processing_time_ms: float = Field(default=0, alias="processingTimeMs")
    request_start_time: Optional[datetime] = Field(default=None, alias="requestStartTime")
    request_end_time: Optional[datetime] = Field(default=None, alias="requestEndTime")

    model_config = ConfigDict(populate_by_name=True)


class ApiMetadata(BaseModel):
    """Metadata for API responses (pagination, timing, etc.)"""
    pagination: Optional[PaginationMetadata] = None
    timing: Optional[TimingMetadata] = None
    additional: Optional[Dict[str, Any]] = None

    model_config = ConfigDict(populate_by_name=True)


class ApiResponse(BaseModel):
    """
    Standardized API response wrapper for consistent response format.
    Matches the C# ApiResponse<T> structure.
    """
    success: bool = True
    message: str = ""
    data: Optional[Any] = None
    error: Optional[ApiError] = None
    metadata: Optional[ApiMetadata] = None
    timestamp: datetime = Field(default_factory=datetime.utcnow)

    model_config = ConfigDict(populate_by_name=True)

    @classmethod
    def ok(cls, data: Any = None, message: str = "Success", metadata: Optional[ApiMetadata] = None) -> "ApiResponse":
        """Create a successful response"""
        return cls(
            success=True,
            message=message,
            data=data,
            metadata=metadata
        )

    @classmethod
    def fail(
        cls,
        message: str,
        error_code: Optional[str] = None,
        details: Optional[Any] = None,
        trace_id: Optional[str] = None
    ) -> "ApiResponse":
        """Create an error response"""
        return cls(
            success=False,
            message=message,
            error=ApiError(
                code=error_code or "UNKNOWN_ERROR",
                message=message,
                details=details,
                trace_id=trace_id
            )
        )

    @classmethod
    def from_exception(cls, exception: Exception, custom_message: Optional[str] = None) -> "ApiResponse":
        """Create an error response from an exception"""
        return cls(
            success=False,
            message=custom_message or str(exception),
            error=ApiError(
                code=exception.__class__.__name__,
                message=str(exception),
                details=None  # Don't include stack trace in production
            )
        )

    def to_dict(self) -> Dict[str, Any]:
        """Convert to dictionary for JSON serialization with camelCase keys"""
        result = {
            "success": self.success,
            "message": self.message,
            "timestamp": self.timestamp.isoformat() if self.timestamp else None
        }

        if self.data is not None:
            result["data"] = self.data

        if self.error is not None:
            result["error"] = {
                "code": self.error.code,
                "message": self.error.message,
            }
            if self.error.details is not None:
                result["error"]["details"] = self.error.details
            if self.error.trace_id is not None:
                result["error"]["traceId"] = self.error.trace_id

        if self.metadata is not None:
            result["metadata"] = self.metadata.model_dump(by_alias=True, exclude_none=True)

        return result


# Convenience functions for creating responses
def ok_response(data: Any = None, message: str = "Success") -> ApiResponse:
    """Create a successful API response"""
    return ApiResponse.ok(data, message)


def error_response(message: str, error_code: str = "ERROR", details: Any = None) -> ApiResponse:
    """Create an error API response"""
    return ApiResponse.fail(message, error_code, details)


def not_found_response(message: str = "Resource not found") -> ApiResponse:
    """Create a 404 not found response"""
    return ApiResponse.fail(message, "NOT_FOUND")


def bad_request_response(message: str = "Bad request", details: Any = None) -> ApiResponse:
    """Create a 400 bad request response"""
    return ApiResponse.fail(message, "BAD_REQUEST", details)


def unauthorized_response(message: str = "Unauthorized") -> ApiResponse:
    """Create a 401 unauthorized response"""
    return ApiResponse.fail(message, "UNAUTHORIZED")


def forbidden_response(message: str = "Forbidden") -> ApiResponse:
    """Create a 403 forbidden response"""
    return ApiResponse.fail(message, "FORBIDDEN")


def internal_error_response(message: str = "Internal server error", details: Any = None) -> ApiResponse:
    """Create a 500 internal error response"""
    return ApiResponse.fail(message, "INTERNAL_ERROR", details)
