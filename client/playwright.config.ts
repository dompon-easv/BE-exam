import {defineConfig, devices} from '@playwright/test'

export default defineConfig({
    //keep E2E spec files isolated outside React source code
    testDir: './e2e',
    
    //run tests against SQLite e2e db to prevent write-lock contention and cross-tests mutation
    fullyParallel: false,
    workers: 1,
    
    //fail CI if test.only() is left in a spec file
    forbidOnly: !!process.env.CI,
    
    //retry transient failures up to 2 times in CI - fails locally immediately
    retries: process.env.CI ? 2 : 0,
    
    //print terminal progess and generate HTML repport for debugging failures
    reporter: [['html', {open: 'never'}], ['list']],
    
    use: {
        //dedicated e2e frontend port not to have collision with local dev's
        baseURL: 'http://localhost:3001',
        
        //record full Playwright traces on retry and screnshoots in failure
        trace: 'on-first-retry',
        screenshot: 'only-on-failure',
    },
    
    //run Desktop Chromium for fast , standardized local and CI execution
    projects: [
        {
            name: 'chromium',
            use: {... devices['Desktop Chrome']}
        },
    ],
    
    //automatically both backend and frontend before tests and stop them after
    webServer: [
        {
            //start isolated .NET API on port 5155 and wait for /health 200OK
            command: 'bun e2e/scripts/start-backend.ts',
            url: 'http://127.0.0.1:5155/health',
            reuseExistingServer: false,
            timeout: 120_000,
        },
        {
            //start react frontend on port 3001 wired tot he e2e backend
            command: 'bun src/index.ts',
            url: 'http://localhost:3001',
            reuseExistingServer: false,
            timeout: 30_000,
            env: {
                PORT: '3001',
                BUN_PUBLIC_API_URL: 'http://127.0.0.1:5155',
            },
        },
    ],
});