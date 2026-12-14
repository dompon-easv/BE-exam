import { useState, useEffect } from 'react';
import type { UserDto } from './UserCard';
import { useBackdropDismiss } from '../hooks/useBackdropDismiss';
import '../css/modal.css';

interface UserModalProps {
    isOpen: boolean;
    userToEdit?: UserDto | null;
    onClose: () => void;
    onSave: (userData: { firstName: string; lastName: string; email: string; password?: string }) => void;
    onDeactivate?: (id: string) => void;
}

// Generate a 14-character cryptographically random temporary password using Web Crypto CSPRNG
function generateTemporaryPassword(length = 14): string {
    const alphabet = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$%';
    const randomValues = new Uint32Array(length);
    crypto.getRandomValues(randomValues);
    return Array.from(randomValues, (v) => alphabet[v % alphabet.length]).join('');
}

export function UserModal({ isOpen, userToEdit, onClose, onSave, onDeactivate }: UserModalProps) {
    const [firstName, setFirstName] = useState('');
    const [lastName, setLastName] = useState('');
    const [email, setEmail] = useState('');
    const [temporaryPassword, setTemporaryPassword] = useState('');

    const isEditing = Boolean(userToEdit);

    useEffect(() => {
        if (userToEdit) {
            setFirstName(userToEdit.firstName || '');
            setLastName(userToEdit.lastName || '');
            setEmail(userToEdit.email || '');
            setTemporaryPassword('');
        } else if (isOpen) {
            setFirstName('');
            setLastName('');
            setEmail('');
            // Pre-populate a unique CSPRNG temporary password for every newly created employee
            setTemporaryPassword(generateTemporaryPassword());
        }
    }, [userToEdit, isOpen]);

    // Register backdrop mousedown/click handlers unconditionally before any early return (Rules of Hooks).
    const backdropHandlers = useBackdropDismiss(onClose);

    if (!isOpen) return null;

    const handleSubmit = (e: React.FormEvent) => {
        e.preventDefault();
        if (!firstName.trim() || !lastName.trim()) return;
        if (!isEditing && temporaryPassword.length < 8) return;
        onSave({
            firstName: firstName.trim(),
            lastName: lastName.trim(),
            email: email.trim(),
            ...(isEditing ? {} : { password: temporaryPassword }),
        });
    };

    return (
        // Spread onMouseDown and onClick so only direct backdrop clicks dismiss the modal
        <div className="modal-backdrop" {...backdropHandlers} role="presentation">
            {/* stopPropagation is unnecessary because e.target === e.currentTarget ignores child events */}
            <div
                className="modal-card"
                role="dialog"
                aria-modal="true"
                aria-labelledby="modal-title"
            >
                <button
                    type="button"
                    className="modal-close-btn"
                    onClick={onClose}
                    aria-label="Close dialog"
                >
                    ✕
                </button>

                {/* Top Avatar with Badge */}
                <div className="modal-avatar-wrapper">
                    <div className="modal-avatar">
                        <span className="modal-avatar-icon">👤</span>
                    </div>
                    <span className="modal-avatar-plus">+</span>
                </div>

                {/* Header */}
                <div className="modal-header">
                    <span className="modal-eyebrow">TEAM MANAGEMENT</span>
                    <h2 id="modal-title" className="modal-title">
                        {isEditing ? 'Edit employee' : 'Add a new employee'}
                    </h2>
                    <p className="modal-subtitle">
                        {isEditing
                            ? "Update the employee's details below."
                            : "Enter the employee's details to add them to your team."}
                    </p>
                </div>

                {/* Form */}
                <form className="modal-form" onSubmit={handleSubmit}>
                    <div className="form-row">
                        <div className="form-field">
                            <label htmlFor="user-first-name" className="field-label">
                                FIRST NAME
                            </label>
                            <input
                                id="user-first-name"
                                type="text"
                                className="field-input"
                                placeholder="e.g. Emil"
                                value={firstName}
                                onChange={(e) => setFirstName(e.target.value)}
                                autoFocus
                                required
                            />
                        </div>

                        <div className="form-field">
                            <label htmlFor="user-last-name" className="field-label">
                                LAST NAME
                            </label>
                            <input
                                id="user-last-name"
                                type="text"
                                className="field-input"
                                placeholder="e.g. Petersen"
                                value={lastName}
                                onChange={(e) => setLastName(e.target.value)}
                                required
                            />
                        </div>
                    </div>

                    <div className="form-field">
                        <label htmlFor="user-email" className="field-label">
                            EMAIL ADDRESS
                        </label>
                        <input
                            id="user-email"
                            type="email"
                            className="field-input"
                            placeholder="e.g. emil.petersen@businessesbjerg.dk"
                            value={email}
                            onChange={(e) => setEmail(e.target.value)}
                            required
                        />
                    </div>

                    {!isEditing && (
                        <div className="form-field">
                            <label htmlFor="user-temp-password" className="field-label">
                                TEMPORARY PASSWORD (MIN. 8 CHARACTERS)
                            </label>
                            <input
                                id="user-temp-password"
                                type="text"
                                className="field-input"
                                value={temporaryPassword}
                                onChange={(e) => setTemporaryPassword(e.target.value)}
                                minLength={8}
                                required
                            />
                        </div>
                    )}

                    <div className="modal-actions">
                        {isEditing && userToEdit && onDeactivate && userToEdit.role !== 'SystemOwner' && (
                            <button
                                type="button"
                                className="btn-modal-cancel"
                                onClick={() => onDeactivate(userToEdit.id)}
                            >
                                DEACTIVATE
                            </button>
                        )}
                        <button type="button" className="btn-modal-cancel" onClick={onClose}>
                            CANCEL
                        </button>
                        <button type="submit" className="btn-modal-submit">
                            <span>+</span>
                            <span>{isEditing ? 'SAVE CHANGES' : 'ADD EMPLOYEE'}</span>
                        </button>
                    </div>
                </form>
            </div>
        </div>
    );
}