import { expect, test } from '@playwright/test';
import { loginAs, logout, TEST_USERS } from './helpers/auth';

test.describe('Authentication and Session Lifecycle', () => {
    test('unauthenticated users are redirected from protected routes to /login', async ({ page }) => {
        // Verify React Router blocks unauthenticated access across Employee and Management URLs.                                                                             
        for (const protectedPath of ['/book', '/my-vacations', '/users', '/presets']) {
            await page.goto(protectedPath);
            await expect(page).toHaveURL(/\/login$/);
        }
    });

    test('invalid credentials show error alert and do not store a JWT', async ({ page }) => {
        await page.goto('/login');
        await page.getByLabel(/EMAIL OR ROLE IDENTIFIER/i).fill(TEST_USERS.employeeAnna.email);
        await page.getByLabel(/PASSWORD/i).fill('WrongPassword999!');
        await page.getByRole('button', { name: /SIGN IN/i }).click();

        // LoginView renders authentication errors inside an element with role="alert".                                                                                       
        await expect(page.getByRole('alert')).toBeVisible();
        await expect(page).toHaveURL(/\/login$/);

        // Confirm AuthProvider did not write a token to sessionStorage on HTTP 401.                                                                                          
        const token = await page.evaluate(() => sessionStorage.getItem('token'));
        expect(token).toBeNull();
    });
    
    test('valid login persists across reload and logout clears session token', async ({ page }) => {
        await loginAs(page, TEST_USERS.employeeAnna);

        // Employee root route (/) renders MyVacationBank.                                                                                                                    
        await expect(page.getByRole('heading', { name: 'Your Holiday Overview' })).toBeVisible();

        // Reload page to verify AuthProvider restores the JWT from sessionStorage.                                                                                           
        await page.reload();
        await expect(page.getByRole('heading', { name: 'Your Holiday Overview' })).toBeVisible();

        // Log out and confirm JWT is removed from sessionStorage and protected routes redirect.                                                                              
        await logout(page);
        const tokenAfterLogout = await page.evaluate(() => sessionStorage.getItem('token'));
        expect(tokenAfterLogout).toBeNull();

        await page.goto('/book');
        await expect(page).toHaveURL(/\/login$/);
    });
});                          