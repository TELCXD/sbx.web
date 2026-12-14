const path = require('node:path');
const { test, expect } = require('@playwright/test');

const authFile = path.join(__dirname, '..', 'playwright', '.auth', 'admin.json');

test('inicia sesión como administrador de QA', async ({ page }) => {
  const user = process.env.QA_ADMIN_USER || 'qa.admin';
  const password = process.env.QA_ADMIN_PASSWORD || 'Test123*';

  await page.goto('/login');
  await page.locator('input[name="Input.UserName"]').fill(user);
  await page.locator('input[name="Input.Password"]').fill(password);
  await page.locator('button.sbx-auth-button').click();

  await page.waitForURL((url) => !url.pathname.startsWith('/login'), { timeout: 30_000 });
  await expect(page.locator('.sbx-alert-warning')).toHaveCount(0);

  await page.context().storageState({ path: authFile });
});
