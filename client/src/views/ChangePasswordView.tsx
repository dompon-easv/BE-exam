import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { useAuth } from '@/auth/AuthProvider.tsx';
import { MyApi } from '@/api/client.ts';
import '../css/loginView.css';

// Extract a human-readable error message from ASP.NET Core ProblemDetails or Response errors
function extractApiError(err: any, fallback: string): string {
    const validationErrors = err?.error?.errors;
    if (validationErrors && typeof validationErrors === 'object') {
        const messages = Object.values(validationErrors).flat().join(' ');
        if (messages) return messages;
    }
    return err?.error?.detail || err?.error?.title || err?.error?.message || fallback;
}

export function ChangePasswordView() {
    const navigate = useNavigate();
    const { user, completePasswordChange, logout } = useAuth();

    // Local controlled form state for password rotation fields
    const [currentPassword, setCurrentPassword] = useState('');
    const [newPassword, setNewPassword] = useState('');
    const [confirmPassword, setConfirmPassword] = useState('');
    const [error, setError] = useState<string | null>(null);
    const [isSubmitting, setIsSubmitting] = useState(false);

    const handleSubmit = async (e: FormEvent) => {
        e.preventDefault();
        if (isSubmitting) return;
        setError(null);

        // Mirror backend validation rules before sending the network request
        if (newPassword.length < 8) {
            setError('New password must be at least 8 characters long.');
            return;
        }
        if (newPassword === currentPassword) {
            setError('New password must be different from your current password.');
            return;
        }
        if (newPassword !== confirmPassword) {
            setError('New password and confirmation do not match.');
            return;
        }

        setIsSubmitting(true);
        try {
            // Submit authenticated password rotation to POST /api/Auth/change-password
            await MyApi.api.authChangePassword({
                currentPassword,
                newPassword,
            });

            // Clear sensitive inputs from React state before unlocking portal routes
            setCurrentPassword('');
            setNewPassword('');
            setConfirmPassword('');

            // Clear mustChangePassword gate and route user to their role landing page
            completePasswordChange();
            navigate('/', { replace: true });
        } catch (err: any) {
            setError(extractApiError(err, 'Could not update password. Please verify your current password.'));
        } finally {
            setIsSubmitting(false);
        }
    };

    const handleLogout = () => {
        logout();
        navigate('/login', { replace: true });
    };

    return (
        <div className="login-page-wrapper">
            <main className="login-card-container">
                <header className="login-header">
                    <span className="login-eyebrow">SECURITY CHECK</span>
                    <h1 className="login-title">Change Password</h1>
                    <p className="login-subtitle">
                        {user?.name ? `Welcome, ${user.name}. ` : ''}
                        You must replace your temporary password before accessing the Holiday Portal.
                    </p>
                </header>

                <div className="login-card">
                    {error && (
                        <div className="login-error-banner" role="alert">
                            <i className="error-icon" aria-hidden="true" />
                            <span>{error}</span>
                        </div>
                    )}

                    <form className="login-form" onSubmit={handleSubmit}>
                        <div className="form-group">
                            <label htmlFor="current-password" className="form-label">
                                CURRENT (TEMPORARY) PASSWORD
                            </label>
                            <input
                                id="current-password"
                                type="password"
                                className="form-input"
                                value={currentPassword}
                                onChange={(e) => setCurrentPassword(e.target.value)}
                                autoComplete="current-password"
                                autoFocus
                                required
                            />
                        </div>

                        <div className="form-group">
                            <label htmlFor="new-password" className="form-label">
                                NEW PASSWORD (MIN. 8 CHARACTERS)
                            </label>
                            <input
                                id="new-password"
                                type="password"
                                className="form-input"
                                value={newPassword}
                                onChange={(e) => setNewPassword(e.target.value)}
                                autoComplete="new-password"
                                minLength={8}
                                required
                            />
                        </div>

                        <div className="form-group">
                            <label htmlFor="confirm-password" className="form-label">
                                CONFIRM NEW PASSWORD
                            </label>
                            <input
                                id="confirm-password"
                                type="password"
                                className="form-input"
                                value={confirmPassword}
                                onChange={(e) => setConfirmPassword(e.target.value)}
                                autoComplete="new-password"
                                minLength={8}
                                required
                            />
                        </div>

                        <button type="submit" className="btn-login-submit" disabled={isSubmitting}>
                            <span>{isSubmitting ? 'UPDATING...' : 'UPDATE PASSWORD'}</span>
                            <span className="btn-arrow" aria-hidden="true">›</span>
                        </button>

                        <button
                            type="button"
                            className="btn-login-secondary"
                            onClick={handleLogout}
                            disabled={isSubmitting}
                        >
                            SIGN OUT
                        </button>
                    </form>
                </div>
            </main>

            <footer className="portal-footer">
                <span className="footer-brand">HOLIDAY PORTAL</span>
                <span className="footer-service">EMPLOYEE SELF-SERVICE</span>
            </footer>
        </div>
    );
}
