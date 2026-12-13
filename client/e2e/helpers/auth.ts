import { expect, type Page} from '@playwright/test';

//seeded demo accounts 
export const TEST_USERS = {
    systemOwner: {
        email: 'system_owner@businessesbjerg.dk',
        password: 'Test1234',
        name: 'Michael Brown',
    },
    accountant: {
        email: 'accountant@businessesbjerg.dk',
        password: 'Test1234',
        name: 'Sarah Black',
    },
    employeeAnna: {
        email: 'anna.jensen@businessesbjerg.dk',
        password: 'Test1234',
        name: 'Anna Jensen',
    },
} as const;

//direct base URL of the isolated E2E backend for server-side security assertions.                                                                                           
export const E2E_API_URL = 'http://127.0.0.1:5155';

//login , submit credentials and wait for auth UI
export async function loginAs(
    page: Page,
    credentials: { email: string; password: string }
): Promise<void> {
    await page.goto('/login');

    //locate inputs using <label htmlFor="..."> text defined in LoginView.tsx.                                                                                               
    await page.getByLabel(/EMAIL OR ROLE IDENTIFIER/i).fill(credentials.email);
    await page.getByLabel(/PASSWORD/i).fill(credentials.password);
    await page.getByRole('button', {name: /SIGN IN/i}).click();

    //assert browser navigated away from /login and rendered NavBar LOGOUT button
    await expect(page).not.toHaveURL(/\/login$/);
    await expect(page.getByRole('button', {name: 'LOGOUT'})).toBeVisible();
}

export async function logout(page: Page): Promise<void> {
    await page.getByRole('button', { name: 'LOGOUT' }).click();
    await expect(page).toHaveURL(/\/login$/);
}    
