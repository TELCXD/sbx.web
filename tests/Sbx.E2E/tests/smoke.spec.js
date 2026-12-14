const { test, expect } = require('@playwright/test');

test.describe('Smoke @smoke', () => {
  test('health responde OK', async ({ request }) => {
    const response = await request.get('/health');
    expect(response.status()).toBe(200);
    expect((await response.text()).trim()).toBe('"OK"');
  });

  test.describe('login anónimo', () => {
    test.use({ storageState: { cookies: [], origins: [] } });

    test('la página de login se renderiza', async ({ page }) => {
      await page.goto('/login');
      await expect(page.getByRole('heading', { name: 'Inicio de sesión' })).toBeVisible();
      await expect(page.locator('input[name="Input.UserName"]')).toBeVisible();
      await expect(page.locator('input[name="Input.Password"]')).toBeVisible();
    });
  });

  test('navegación autenticada a los módulos principales', async ({ page }) => {
    const modules = [
      '/productos',
      '/ventas',
      '/clientes',
      '/inventario',
      '/configuracion'
    ];

    for (const path of modules) {
      await page.goto(path);
      await expect(page.locator('.sbx-alert-warning')).toHaveCount(0);
      await expect(page.locator('body')).not.toContainText('Unhandled exception');
      await expect(page.locator('body')).not.toContainText('Debes iniciar sesión');
    }
  });

  test('cerrar sesión regresa al login', async ({ page }) => {
    await page.goto('/');
    const response = await page.request.post('/auth/signout', { maxRedirects: 0 });
    expect(response.status()).toBe(302);

    await page.goto('/productos');
    await expect(page).toHaveURL(/\/login/);
    await expect(page.getByRole('heading', { name: 'Inicio de sesión' })).toBeVisible();
  });
});
