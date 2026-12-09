import type { PlaywrightTestConfig } from '@playwright/test';
import fs from 'node:fs';

const systemChrome = '/usr/bin/google-chrome';

const config: PlaywrightTestConfig = {
	testDir: './tests',
	timeout: 30_000,
	retries: 0,
	workers: 2,
	use: {
		baseURL: process.env.REGISTRY_BASE_URL ?? 'http://127.0.0.1:4181',
		launchOptions: fs.existsSync(systemChrome) ? { executablePath: systemChrome } : undefined
	},
	webServer: process.env.REGISTRY_BASE_URL
		? undefined
		: {
				command: 'pnpm preview',
				url: 'http://127.0.0.1:4181',
				reuseExistingServer: true,
				timeout: 30_000
			}
};

export default config;
