import {Api} from './Api';



const API_BASE_URL = process.env.BUN_PUBLIC_API_URL || 'http://localhost:5154';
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