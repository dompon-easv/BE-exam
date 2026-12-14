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

    test('newly created employee is forced to change temporary password on first login', async ({ page }) => {
        // SystemOwner creates a new employee using the CSPRNG-generated temporary password.
        await loginAs(page, TEST_USERS.systemOwner);
        await expect(page).toHaveURL(/\/users$/);

        const uniqueEmail = `firstlogin.${Date.now()}@businessesbjerg.dk`;
        const newPassword = 'RotatedPassword99!';

        await page.getByRole('button', { name: 'Add employee' }).click();
        await page.getByLabel(/FIRST NAME/i).fill('Clara');
        await page.getByLabel(/LAST NAME/i).fill('Nissen');
        await page.getByLabel(/EMAIL ADDRESS/i).fill(uniqueEmail);

        // Read the auto-generated temporary password from the modal input before submitting.
        const tempPasswordInput = page.getByLabel(/TEMPORARY PASSWORD/i);
        const tempPassword = await tempPasswordInput.inputValue();
        expect(tempPassword.length).toBeGreaterThanOrEqual(8);

        await page.getByRole('dialog').getByRole('button', { name: /ADD EMPLOYEE/i }).click();
        await expect(page.getByText('Clara Nissen')).toBeVisible();
        await logout(page);

        // Log in as the newly created employee and confirm redirect to /change-password.
        await page.goto('/login');
        await page.getByLabel(/EMAIL OR ROLE IDENTIFIER/i).fill(uniqueEmail);
        await page.getByLabel(/PASSWORD/i).fill(tempPassword);
        await page.getByRole('button', { name: /SIGN IN/i }).click();

        await expect(page).toHaveURL(/\/change-password$/);
        await expect(page.getByRole('heading', { name: 'Change Password' })).toBeVisible();

        // Confirm protected routes and reloads stay locked on /change-password until rotated.
        await page.goto('/book');
        await expect(page).toHaveURL(/\/change-password$/);
        await page.reload();
        await expect(page).toHaveURL(/\/change-password$/);

        // Rotate password via ChangePasswordView and verify access unlocks to MyVacationBank.
        await page.getByLabel(/CURRENT \(TEMPORARY\) PASSWORD/i).fill(tempPassword);
        await page.getByLabel(/NEW PASSWORD \(MIN\. 8 CHARACTERS\)/i).fill(newPassword);
        await page.getByLabel(/CONFIRM NEW PASSWORD/i).fill(newPassword);
        await page.getByRole('button', { name: /UPDATE PASSWORD/i }).click();

        await expect(page.getByRole('heading', { name: 'Your Holiday Overview' })).toBeVisible();

        // Log out and confirm the new password logs in directly without /change-password.
        await logout(page);
        await loginAs(page, { email: uniqueEmail, password: newPassword });
        await expect(page.getByRole('heading', { name: 'Your Holiday Overview' })).toBeVisible();
    });
});                          