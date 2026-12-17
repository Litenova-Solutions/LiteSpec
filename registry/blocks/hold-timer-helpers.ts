// Pure helpers of the HoldTimer item: the whole seconds left on a hold, its phase, its clock text and the moments a screen reader is told about.
// Every helper takes the instant as an argument. None reads the clock, so a test drives time with plain numbers.

/** The phase of a hold: running, in its warning window, or expired. */
export type HoldPhase = 'running' | 'warning' | 'expired';

/** The moment a live region speaks: the warning threshold, half a minute, ten seconds, or expiry. */
export type HoldAnnouncement = 'warning' | 'thirty-seconds' | 'ten-seconds' | 'expired';

/** The warning window when the consumer gives none: the last minute. */
export const DEFAULT_WARN_AT_SECONDS = 60;

const HALF_MINUTE_SECONDS = 30;
const TEN_SECONDS = 10;

/**
 * The whole seconds left on a hold at an instant, rounded up so that the clock reads zero only at the expiry instant.
 * @param expiresAt the expiry as an ISO instant with an offset, such as 2026-12-13T10:15:00Z.
 * @param now the current instant in milliseconds since the epoch.
 * @returns whole seconds, zero or more. Zero at and after the expiry.
 * @throws RangeError when expiresAt does not parse as an instant, or now is not a finite number.
 */
export function holdRemainingOf(expiresAt: string, now: number): number {
	const expiry = Date.parse(expiresAt);
	if (Number.isNaN(expiry)) {
		throw new RangeError(`The hold expiry must be an ISO instant, got "${expiresAt}".`);
	}
	if (!Number.isFinite(now)) {
		throw new RangeError(`The current instant must be a finite number of milliseconds, got ${now}.`);
	}
	const millis = expiry - now;
	if (millis <= 0) {
		return 0;
	}
	return Math.ceil(millis / 1000);
}

/**
 * The phase of a hold from the seconds left. Expired at zero, warning at or below the warn threshold, running above it.
 * @param remainingSeconds whole seconds left, from holdRemainingOf.
 * @param warnAtSeconds the warn threshold, a whole number of one or more. Defaults to sixty.
 * @returns the phase.
 * @throws RangeError when the remaining seconds are negative or not whole, or the threshold is not a whole number of one or more.
 */
export function holdPhaseOf(remainingSeconds: number, warnAtSeconds: number = DEFAULT_WARN_AT_SECONDS): HoldPhase {
	checkSeconds(remainingSeconds, 'remaining seconds');
	checkThreshold(warnAtSeconds);
	if (remainingSeconds === 0) {
		return 'expired';
	}
	return remainingSeconds <= warnAtSeconds ? 'warning' : 'running';
}

/**
 * The clock text of a number of seconds: m:ss, or h:mm:ss from one hour. Seconds and minutes are zero-padded.
 * @param remainingSeconds whole seconds, zero or more.
 * @returns the clock, such as 0:05, 12:00 or 1:02:03.
 * @throws RangeError when the seconds are negative or not whole.
 */
export function holdClockText(remainingSeconds: number): string {
	checkSeconds(remainingSeconds, 'remaining seconds');
	const hours = Math.floor(remainingSeconds / 3600);
	const minutes = Math.floor((remainingSeconds % 3600) / 60);
	const seconds = remainingSeconds % 60;
	const ss = String(seconds).padStart(2, '0');
	if (hours > 0) {
		return `${hours}:${String(minutes).padStart(2, '0')}:${ss}`;
	}
	return `${minutes}:${ss}`;
}

/**
 * The moment a live region speaks at this second, or null for every other second. The moments are the warn threshold, thirty seconds, ten seconds and expiry, so a screen reader hears at most four messages from a minute-long hold, never one per second.
 * The threshold wins when it coincides with thirty or ten seconds, so each second names one moment.
 * @param remainingSeconds whole seconds left, zero or more.
 * @param warnAtSeconds the warn threshold, a whole number of one or more.
 * @returns the moment, or null.
 * @throws RangeError as holdPhaseOf does.
 */
export function holdAnnouncementOf(
	remainingSeconds: number,
	warnAtSeconds: number = DEFAULT_WARN_AT_SECONDS
): HoldAnnouncement | null {
	checkSeconds(remainingSeconds, 'remaining seconds');
	checkThreshold(warnAtSeconds);
	if (remainingSeconds === 0) {
		return 'expired';
	}
	if (remainingSeconds === warnAtSeconds) {
		return 'warning';
	}
	if (remainingSeconds === HALF_MINUTE_SECONDS) {
		return 'thirty-seconds';
	}
	if (remainingSeconds === TEN_SECONDS) {
		return 'ten-seconds';
	}
	return null;
}

function checkSeconds(value: number, name: string): void {
	if (!Number.isInteger(value) || value < 0) {
		throw new RangeError(`The ${name} must be a whole number of zero or more, got ${value}.`);
	}
}

function checkThreshold(warnAtSeconds: number): void {
	if (!Number.isInteger(warnAtSeconds) || warnAtSeconds < 1) {
		throw new RangeError(`The warn threshold must be a whole number of one or more, got ${warnAtSeconds}.`);
	}
}
