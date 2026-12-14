const { test, expect } = require('@playwright/test');

test.describe('Responsividad @smoke', () => {
  const modules = ['/productos', '/ventas', '/clientes', '/inventario', '/configuracion'];

  for (const path of modules) {
    test(`sin desborde horizontal en ${path}`, async ({ page }) => {
      await page.goto(path);
      await expect(page.locator('.sbx-alert-warning')).toHaveCount(0);

      const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth > document.documentElement.clientWidth + 1
      );
      expect(overflow, `Desborde horizontal en ${path}`).toBe(false);
    });
  }
});
