/**
 * Compute CSS object-position value from focal point coordinates.
 * When no focal point is available, defaults to center (50% 50%).
 */
export function getFocalPointStyle(focalPointX?: number, focalPointY?: number): string {
	const x = focalPointX != null ? Math.round(focalPointX * 100) : 50;
	const y = focalPointY != null ? Math.round(focalPointY * 100) : 50;
	return `${x}% ${y}%`;
}
