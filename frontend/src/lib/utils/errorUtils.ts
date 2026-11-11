/**
 * Safely extracts an error message from an unknown error value.
 * Use in catch blocks: catch (error: unknown) { const msg = getErrorMessage(error); }
 */
export function getErrorMessage(error: unknown): string {
    if (error instanceof Error) return error.message;
    if (typeof error === 'string') return error;
    if (error && typeof error === 'object' && 'message' in error) {
        return String((error as { message: unknown }).message);
    }
    return 'An unknown error occurred';
}

/**
 * Type guard to check if an error has a statusCode property.
 */
export function hasStatusCode(error: unknown): error is { statusCode: number; message?: string } {
    return typeof error === 'object' && error !== null && 'statusCode' in error;
}

/**
 * Type guard to check if an error has a GeolocationPositionError-like code property.
 */
export function hasGeolocationErrorCode(error: unknown): error is { code: number; message?: string } {
    return typeof error === 'object' && error !== null && 'code' in error && typeof (error as { code: unknown }).code === 'number';
}
