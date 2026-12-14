import { expect, test } from '@playwright/test';
import { E2E_API_URL, loginAs, TEST_USERS } from './helpers/auth';

test.describe('Role-Based Access Control (OWASP A01)', () => {
    test('Employee is blocked from /presets, /users, and GET /api/User', async ({ page }) => {
        await loginAs(page, TEST_USERS.employeeAnna);

        // 1. Verify /presets client route guard redirects Employee back to home (/).                                                                                         
        await page.goto('/presets');
        await expect(page).toHaveURL(/\/$/);

        // 2. Verify backend enforces HTTP 403 Forbidden when called directly with Employee JWT.                                                                              
        // Client route hiding alone is never a security boundary without server-side authorization.                                                                          
        const employeeToken = await page.evaluate(() => sessionStorage.getItem('token'));
        expect(employeeToken).toBeTruthy();

        const usersApiResponse = await page.request.get(`${E2E_API_URL}/api/User`, {
            headers: { Authorization: `Bearer ${employeeToken}` },
        });
        expect(usersApiResponse.status()).toBe(403);

        // 3. Verify frontend route guard also blocks Employee from /users (TDD Red until App.tsx is fixed).                                                                  
        await page.goto('/users');
        await expect(page).toHaveURL(/\/$/);
    });

    test('Accountant lands on /users and is blocked from /presets', async ({ page }) => {
        await loginAs(page, TEST_USERS.accountant);

        // Accountant root redirects to /users (TeamManagementView).                                                                                                          
        await expect(page).toHaveURL(/\/users$/);
        await expect(page.getByRole('heading', { name: 'Team management' })).toBeVisible();
        await expect(page.getByText(TEST_USERS.employeeAnna.name)).toBeVisible();

        // Accountant must not access SystemOwner-only Company Presets.                                                                                                       
        await page.goto('/presets');
        await expect(page).not.toHaveURL(/\/presets$/);
    });

    test('SystemOwner can access /presets and sees seeded statutory agreements', async ({ page }) => {
        await loginAs(page, TEST_USERS.systemOwner);

        await page.goto('/presets');
        await expect(page).toHaveURL(/\/presets$/);
        await expect(page.getByRole('heading', { name: 'Company presets' })).toBeVisible();
        await expect(page.getByText('The Holiday Act')).toBeVisible();
    });
});                                       