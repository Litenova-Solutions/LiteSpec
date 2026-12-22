import type { PlaywrightTestConfig } from '@playwright/test';
import fs from 'node:fs';
import os from 'node:os';

const systemChrome = '/usr/bin/google-chrome';

const config: PlaywrightTestConfig = {
	testDir: './tests',
	fullyParallel: true,
	// A matrix test renders up to 40 rows of one preview (stress-matrix.ts), so it needs more than the 30 s of a single render.
	timeout: 180_000,
	retries: 0,
	// Golden screenshots compare pixels, which differ by operating system, so each
	// platform keeps its own baseline. On one platform and one browser a rendering is
	// repeatable, so the tolerance is a count of pixels, small enough that a changed word fails.
	expect: {
		toHaveScreenshot: {
			maxDiffPixels: 100,
			animations: 'disabled',
			caret: 'hide',
			scale: 'css'
		}
	},
	snapshotPathTemplate: '{testDir}/goldens/{arg}-{platform}{ext}',
	workers: process.env.PLAYWRIGHT_WORKERS
		? Number(process.env.PLAYWRIGHT_WORKERS)
		: Math.max(2, Math.min(os.cpus().length - 2, process.env.CI ? 4 : 16)),
	use: {
		baseURL: process.env.REGISTRY_BASE_URL ?? 'http://127.0.0.1:4181',
		launchOptions: fs.existsSync(systemChrome) ? { executablePath: systemChrome } : undefined
	},
	webServer: process.env.REGISTRY_BASE_URL
		? undefined
		: {
				command: 'pnpm preview',
				url: 'http://127.0.0.1:4181',
				reuseExistingServer: Boolean(process.env.PLAYWRIGHT_REUSE_SERVER),
				timeout: 30_000
			}
};

export default config;
