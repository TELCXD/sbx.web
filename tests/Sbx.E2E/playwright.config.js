const { defineConfig, devices } = require('@playwright/test');

const baseURL = process.env.SBX_QA_BASE_URL || 'http://127.0.0.1:5200';

if (!/^http:\/\/(127\.0\.0\.1|localhost)(:\d+)?$/.test(baseURL)) {
  throw new Error(`SBX_QA_BASE_URL debe apuntar a localhost. Valor actual: ${baseURL}`);
}

module.exports = defineConfig({
  testDir: './tests',
  timeout: 90_000,
  expect: { timeout: 15_000 },
  fullyParallel: false,
  workers: 1,
  retries: process.env.CI ? 1 : 0,
  reporter: [
    ['list'],
    ['html', { outputFolder: 'playwright-report', open: 'never' }]
  ],
  use: {
    baseURL,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    video: 'retain-on-failure'
  },
  projects: [
    {
      name: 'setup',
      testMatch: /auth\.setup\.js/
    },
    {
      name: 'chromium',
      use: {
        ...devices['Desktop Chrome'],
        storageState: 'playwright/.auth/admin.json'
      },
      dependencies: ['setup'],
      testIgnore: [/responsive\.spec\.js/, /auth\.setup\.js/]
    },
    {
      name: 'mobile',
      use: {
        ...devices['Pixel 7'],
        storageState: 'playwright/.auth/admin.json'
      },
      dependencies: ['setup'],
      testMatch: /responsive\.spec\.js/
    }
  ]
});
