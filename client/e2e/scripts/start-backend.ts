import { spawn } from 'node:child_process';
import { existsSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

// Store the disposable SQLite database in the OS temp directory so the repository stays clean.  
const e2eDbPath = join(tmpdir(), 'be-exam-e2e-db');

// Remove any leftover SQLite database and WAL/SHM journal files from previous runs                                                                                           
// so DatabaseSeeder starts from a deterministic, empty schema every run.                                                                                                     
function cleanupDatabaseFiles(): void {
    for (const suffix of ['', '-wal', '-shm']) {
        const target = `${e2eDbPath}${suffix}`;
        if (existsSync(target)) {
            rmSync(target, { force: true });
        }
    }
}                   
cleanupDatabaseFiles();

// Resolve the .NET API project path relative to client/ (where Playwright invokes this script)
const apiProjectPath = resolve(process.cwd(), '../server/api/api.csproj');

// Spawn the .NET Web API on dedicated E2E port 5155 to prevent collisions with local dev port 5154
const backendProcess = spawn (
    'dotnet',
    [
        'run',
        '--project',
        apiProjectPath,
        '--no-launch-profile',
        '--urls',
        'http://127.0.0.1:5155',
        ],
    {
        stdio: 'inherit',
        env: {
            ...process.env,
            // IntegrationTests environment triggers DatabaseSeeder demo accounts ("Test1234")                                                                                
            // identically on developer machines and CI Release builds.                                                                                                       
            ASPNETCORE_ENVIRONMENT: 'IntegrationTests',
            // Explicit test-only symmetric HMAC signing key (minimum 32 bytes required by JWT middleware).                                                                   
            JwtSecret: 'E2ETestOnlyJwtSecretKey_MustBeAtLeast32BytesLong!',
            // Point linq2db at the isolated temp SQLite file instead of dev db.db.                                                                                           
            ConnectionStrings__DefaultConnection: `Data Source=${e2eDbPath}`,
            // Permit browser CORS requests exclusively from the dedicated E2E frontend origin.                                                                               
            Cors__AllowedOrigins: 'http://localhost:3001',
        },
    }
);

// Forward termination signals from Playwright to the .NET child process and remove temp DB files.                                                                            
function shutdown(signal: NodeJS.Signals): void {
    backendProcess.kill(signal);
    cleanupDatabaseFiles();
}

process.on('SIGINT', () => shutdown('SIGINT'));
process.on('SIGTERM', () => shutdown('SIGTERM'));

backendProcess.on('exit', (code) => {
    cleanupDatabaseFiles();
    process.exit(code ?? 0);
});                              
