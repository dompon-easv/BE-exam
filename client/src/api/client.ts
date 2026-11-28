import {Api} from './Api';


export const MyApi = new Api<string>({
    baseUrl: 'http://localhost:5154',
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