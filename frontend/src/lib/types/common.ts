// Shared generic wire types mirroring DTOs/Common/*.cs

/**
 * Generic paged result. Mirrors DTOs/Common/PagedResult.cs on the backend.
 * All paginated endpoints return this shape.
 */
export interface PagedResult<T> {
    items: T[];
    totalCount: number;
    page: number;
    pageSize: number;
    totalPages: number;
    hasMore: boolean;
}
