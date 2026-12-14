import {Api} from './Api';

let envApiUrl: string | undefined;
try {
    envApiUrl = process.env.BUN_PUBLIC_API_URL;
} catch {
    envApiUrl = undefined;
}

const isE2EFrontend =
    typeof window !== 'undefined' && window.location.port === '3001';

const API_BASE_URL =
    envApiUrl || (isE2EFrontend ? 'http://127.0.0.1:5155' : 'http://localhost:5154');

//const API_BASE_URL = (typeof process !== 'undefined' && process.env.BUN_PUBLIC_API_URL) ||
  //  'http://localhost:5154';
export const MyApi = new Api<string>({
    baseUrl: API_BASE_URL,
    baseApiParams: {
        secure: true,
    },
    securityWorker: (token) => {
        if (!token) return;
        return {
            headers: {
                Authorization: `Bearer ${token}`,
            },
        };
    },

})

export function showApiError(err: any, fallback = 'Something went wrong.') {
    const validationErrors = err?.error?.errors;

    if (validationErrors && typeof validationErrors === 'object') {
        const messages = Object.values(validationErrors).flat().join('\n');
        if (messages) {
            alert(messages);
            return;
        }
    }

    const message =
        err?.error?.detail ||
        err?.error?.title ||
        err?.error?.message ||
        fallback;

    alert(message);
}