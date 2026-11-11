// C# `DateTime.MinValue` (year 0001) ships over the wire as
// "0001-01-01T00:00:00" when a non-nullable backend DateTime is unset
// (e.g. ApplicationUser.LastLoginDate for a user who has never signed
// in). `new Date(...)` parses it as a valid year-1 date, so the
// formatters need an explicit guard to render "Never" instead of
// "Dec 31, 1, 04:07 PM".
const MIN_REASONABLE_YEAR = 1900;

export function formatDate(date: string | Date | null | undefined, options?: Intl.DateTimeFormatOptions): string {
    if (!date) return 'N/A';
    try {
        const d = typeof date === 'string' ? new Date(date) : date;
        if (isNaN(d.getTime())) return 'Invalid date';
        if (d.getFullYear() < MIN_REASONABLE_YEAR) return 'Never';
        return d.toLocaleDateString('en-US', options ?? { year: 'numeric', month: 'short', day: 'numeric' });
    } catch { return 'Invalid date'; }
}

export function formatDateTime(date: string | Date | null | undefined): string {
    if (!date) return 'N/A';
    try {
        const d = typeof date === 'string' ? new Date(date) : date;
        if (isNaN(d.getTime())) return 'Invalid date';
        if (d.getFullYear() < MIN_REASONABLE_YEAR) return 'Never';
        return d.toLocaleString('en-US', { year: 'numeric', month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' });
    } catch { return 'Invalid date'; }
}

const MS_PER_MINUTE = 60_000;
const MINUTES_PER_HOUR = 60;
const HOURS_PER_DAY = 24;
const DAYS_BEFORE_ABSOLUTE = 30;

export function formatRelativeTime(date: string | Date | null | undefined): string {
    if (!date) return 'N/A';
    try {
        const d = typeof date === 'string' ? new Date(date) : date;
        if (isNaN(d.getTime())) return 'N/A';
        if (d.getFullYear() < MIN_REASONABLE_YEAR) return 'Never';
        const now = new Date();
        const diffMs = now.getTime() - d.getTime();
        const diffMins = Math.floor(diffMs / MS_PER_MINUTE);
        if (diffMins < 1) return 'just now';
        if (diffMins < MINUTES_PER_HOUR) return `${diffMins}m ago`;
        const diffHours = Math.floor(diffMins / MINUTES_PER_HOUR);
        if (diffHours < HOURS_PER_DAY) return `${diffHours}h ago`;
        const diffDays = Math.floor(diffHours / HOURS_PER_DAY);
        if (diffDays < DAYS_BEFORE_ABSOLUTE) return `${diffDays}d ago`;
        return formatDate(date);
    } catch { return 'N/A'; }
}

/**
 * Human-readable duration from a second count, scaling from seconds up to
 * days (e.g. "42s", "3m 10s", "2h 5m", "3d 4h").
 */
export function formatDurationSeconds(seconds: number | null | undefined): string {
    if (!seconds || seconds <= 0 || !isFinite(seconds)) return '0s';
    if (seconds < 60) return `${Math.round(seconds)}s`;
    if (seconds < 3600) return `${Math.floor(seconds / 60)}m ${Math.round(seconds % 60)}s`;
    if (seconds < 86400) {
        return `${Math.floor(seconds / 3600)}h ${Math.floor((seconds % 3600) / 60)}m`;
    }
    return `${Math.floor(seconds / 86400)}d ${Math.floor((seconds % 86400) / 3600)}h`;
}
