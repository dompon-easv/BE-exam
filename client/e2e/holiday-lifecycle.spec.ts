import { expect, test } from '@playwright/test';
import { loginAs, logout, TEST_USERS } from './helpers/auth';

// Compute a deterministic Monday-Friday day number (8..14) in the next calendar month                                                                                        
// so the date is always in the future and never lands on Dec 24 or Dec 31 closed days.                                                                                       
function getNextMonthSafeWeekday(): number {
    const now = new Date();
    const targetYear = now.getMonth() === 11 ? now.getFullYear() + 1 : now.getFullYear();
    const targetMonth = (now.getMonth() + 1) % 12;

    for (let day = 8; day <= 14; day++) {
        const weekday = new Date(targetYear, targetMonth, day).getDay();
        // Exclude Sunday (0) and Saturday (6).                                                                                                                               
        if (weekday !== 0 && weekday !== 6) {
            return day;
        }
    }
    return 10;
}

test.describe('Holiday Request Lifecycle (Employee -> Accountant)', () => {
    test('Employee books a weekday, Accountant approves it, status updates to Upcoming', async ({ page }) => {
        // --- 1. Employee checks balance & forecast, then opens Book Vacation ---                                                                                            
        await loginAs(page, TEST_USERS.employeeAnna);
        await expect(page.getByRole('heading', { name: 'Your Holiday Overview' })).toBeVisible();
        await expect(page.getByText('The Holiday Act').first()).toBeVisible();

        // Exercise forecast mode toggle and return to Today before booking.                                                                                                  
        await page.getByRole('button', { name: 'SEE FORECAST' }).click();
        await expect(page.getByRole('heading', { name: /Projected Balance/i })).toBeVisible();
        await page.getByRole('button', { name: 'SEE TODAY' }).click();

        await page.getByRole('button', { name: /BOOK VACATION/i }).click();
        await expect(page).toHaveURL(/\/book$/);

        // --- 2. Pick a deterministic future weekday in Start Date calendar ---                                                                                              
        const startCalendar = page.locator('.calendar-card').first();
        await startCalendar.getByRole('button', { name: 'Next month' }).click();

        const targetDay = getNextMonthSafeWeekday();
        await startCalendar
            .locator('.calendar-day-cell:not(.day-inactive)')
            .filter({ hasText: new RegExp(`^${targetDay}$`) })
            .click();

        // Wait for seeded holiday periods to finish loading from /api/Holiday/balance.                                                                                       
        await expect(page.locator('.allocation-card').first()).toBeVisible();

        // Select all available period cards so planSplitRequests always finds a spending window                                                                              
        // valid for next month even when today is December crossing into January.                                                                                            
        const unselectedCards = page.locator('.allocation-card:not(.selected)');
        while ((await unselectedCards.count()) > 0) {
            await unselectedCards.first().click();
        }

        // Submit the booking and verify redirect to /my-vacations with Pending Approval status.                                                                              
        const submitButton = page.getByRole('button', { name: /SUBMIT .*VACATION REQUEST/i });
        await expect(submitButton).toBeEnabled();
        await submitButton.click();

        await expect(page).toHaveURL(/\/my-vacations$/);
        await expect(page.getByText('Pending Approval')).toBeVisible();

        // --- 3. Accountant reviews Anna's profile and approves the pending request ---                                                                                      
        await logout(page);
        await loginAs(page, TEST_USERS.accountant);

        const annaCard = page.locator('article.user-card', {
            hasText: TEST_USERS.employeeAnna.name,
        });
        await expect(annaCard.getByText('1 PENDING REQUEST')).toBeVisible();
        await annaCard.getByRole('button', { name: /OPEN PROFILE/i }).click();

        await expect(page.getByRole('heading', { name: TEST_USERS.employeeAnna.name })).toBeVisible();
        await page.getByRole('button', { name: 'Approve vacation request' }).first().click();

        // Confirm pending panel disappears once the request transitions to Approved.                                                                                         
        await expect(page.getByRole('heading', { name: 'Pending vacation requests' })).toBeHidden();

        // --- 4. Employee verifies status transitioned to Upcoming ---                                                                                                       
        await logout(page);
        await loginAs(page, TEST_USERS.employeeAnna);

        await page.getByRole('button', { name: 'My Vacations' }).click();
        await expect(page).toHaveURL(/\/my-vacations$/);
        await expect(page.getByText('Upcoming', {exact: true })).toBeVisible();
        });
    });                                         