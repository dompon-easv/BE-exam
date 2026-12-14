import { useState, useEffect, type FormEvent } from 'react';
import { MyApi } from "../api/client";
import type { VacationAgreementResponseDto } from '../api/Api';
import { useBackdropDismiss } from '../hooks/useBackdropDismiss';
import '../css/view.css';


function getTodayIso(): string {
    return new Date().toLocaleDateString('en-CA'); // YYYY-MM-DD in local time
}

interface PresetModalProps {
    isOpen: boolean;
    agreement: VacationAgreementResponseDto | null;
    onClose: () => void;
    onSuccess: () => void;
}

export function PresetModal({ isOpen, agreement, onClose, onSuccess }: PresetModalProps) {
    const isEditing = Boolean(agreement?.id);
    const today = getTodayIso();

    const [title, setTitle] = useState('');
    const [isMandatory, setIsMandatory] = useState(false);
    const [isOffered, setIsOffered] = useState(true);
    const [validFrom, setValidFrom] = useState(today);
    const [unit, setUnit] = useState('Hours');
    const [rate, setRate] = useState('');

    const [earningStartDay, setEarningStartDay] = useState('');
    const [earningStartMonth, setEarningStartMonth] = useState('');
    const [earningEndDay, setEarningEndDay] = useState('');
    const [earningEndMonth, setEarningEndMonth] = useState('');
    const [earningEndOffset, setEarningEndOffset] = useState('');

    const [usageStartDay, setUsageStartDay] = useState('');
    const [usageStartMonth, setUsageStartMonth] = useState('');
    const [usageEndDay, setUsageEndDay] = useState('');
    const [usageEndMonth, setUsageEndMonth] = useState('');
    const [usageEndOffset, setUsageEndOffset] = useState('');

    const [submitting, setSubmitting] = useState(false);
    const [error, setError] = useState<string | null>(null);

    useEffect(() => {
        const currentToday = getTodayIso();

        if (agreement) {
            const detailsList = agreement.details ?? [];
            const futureDetail = detailsList.find(
                (item) => item.validFrom && item.validFrom > currentToday
            );
            const activeDetail = detailsList.find(
                (item) =>
                    item.validFrom &&
                    item.validFrom <= currentToday &&
                    (!item.validTo || item.validTo >= currentToday)
            );
            const d = futureDetail ?? activeDetail ?? detailsList[detailsList.length - 1];

            setTitle(agreement.title ?? '');
            setIsMandatory(agreement.isMandatory ?? false);
            setIsOffered(agreement.isOffered ?? true);
            setValidFrom(futureDetail?.validFrom ?? currentToday);

            // Normalize unit to match <select> options ("Hours" | "Days")
            const normalizedUnit =
                d?.unit?.toLowerCase() === 'days' ? 'Days' : 'Hours';
            setUnit(normalizedUnit);
            setRate(d?.rate !== null && d?.rate !== undefined ? String(d.rate) : '');

            setEarningStartDay(d?.earningStartDay != null ? String(d.earningStartDay) : '');
            setEarningStartMonth(d?.earningStartMonth != null ? String(d.earningStartMonth) : '');
            setEarningEndDay(d?.earningEndDay != null ? String(d.earningEndDay) : '');
            setEarningEndMonth(d?.earningEndMonth != null ? String(d.earningEndMonth) : '');
            setEarningEndOffset(d?.earningEndOffset != null ? String(d.earningEndOffset) : '');

            setUsageStartDay(d?.usageStartDay != null ? String(d.usageStartDay) : '');
            setUsageStartMonth(d?.usageStartMonth != null ? String(d.usageStartMonth) : '');
            setUsageEndDay(d?.usageEndDay != null ? String(d.usageEndDay) : '');
            setUsageEndMonth(d?.usageEndMonth != null ? String(d.usageEndMonth) : '');
            setUsageEndOffset(d?.usageEndOffset != null ? String(d.usageEndOffset) : '');
        } else {
            setTitle('');
            setIsMandatory(false);
            setIsOffered(true);
            setValidFrom(currentToday);
            setUnit('Hours');
            setRate('');
            setEarningStartDay('');
            setEarningStartMonth('');
            setEarningEndDay('');
            setEarningEndMonth('');
            setEarningEndOffset('');
            setUsageStartDay('');
            setUsageStartMonth('');
            setUsageEndDay('');
            setUsageEndMonth('');
            setUsageEndOffset('');
        }
        setError(null);
    }, [agreement, isOpen]);

    // Register backdrop mousedown/click handlers unconditionally before any early return (Rules of Hooks).
    // Pass submitting as disabled so backdrop clicks cannot dismiss while a save request is in flight.
    const backdropHandlers = useBackdropDismiss(onClose, submitting);

    if (!isOpen) return null;

    const handleSubmit = async (e: FormEvent) => {
        e.preventDefault();
        setSubmitting(true);
        setError(null);

        const payload = {
            title,
            isMandatory,
            validFrom,
            unit,
            rate: rate ? parseFloat(rate) : null,
            earningStartDay: earningStartDay ? parseInt(earningStartDay, 10) : null,
            earningStartMonth: earningStartMonth ? parseInt(earningStartMonth, 10) : null,
            earningEndDay: earningEndDay ? parseInt(earningEndDay, 10) : null,
            earningEndMonth: earningEndMonth ? parseInt(earningEndMonth, 10) : null,
            earningEndOffset: earningEndOffset ? parseInt(earningEndOffset, 10) : 0,
            usageStartDay: usageStartDay ? parseInt(usageStartDay, 10) : null,
            usageStartMonth: usageStartMonth ? parseInt(usageStartMonth, 10) : null,
            usageEndDay: usageEndDay ? parseInt(usageEndDay, 10) : null,
            usageEndMonth: usageEndMonth ? parseInt(usageEndMonth, 10) : null,
            usageEndOffset: usageEndOffset ? parseInt(usageEndOffset, 10) : 0,
        };

        try {
            if (isEditing && agreement?.id) {
                await MyApi.api.presetsUpdateAgreement(
                    { ...payload, isOffered },
                    { id: agreement.id }
                );
            } else {
                await MyApi.api.presetsCreateAgreement(payload);
            }

            onSuccess();
            onClose();
        } catch (err: any) {
            setError(err?.error?.detail || err?.detail || err?.title || 'Failed to save agreement.');
        } finally {
            setSubmitting(false);
        }
    };

    return (
        // Spread onMouseDown and onClick so only direct backdrop clicks dismiss the modal
        <div className="contract-modal-backdrop" {...backdropHandlers}>
            {/* stopPropagation is unnecessary because e.target === e.currentTarget ignores child events */}
            <div className="contract-modal-card">
                <button
                    type="button"
                    className="contract-modal-close"
                    onClick={onClose}
                    aria-label="Close modal"
                >
                    ✕
                </button>

                <div className="contract-modal-avatar-wrapper">
                    <div className="contract-modal-avatar">
                        <span className="contract-avatar-icon">📋</span>
                    </div>
                    <span className="contract-avatar-plus">{isEditing ? '✎' : '+'}</span>
                </div>

                <header className="contract-modal-header">
                    <span className="contract-modal-eyebrow">
                        {isEditing ? 'EDIT POLICY' : 'NEW SCHEME'}
                    </span>
                    <h2 className="contract-modal-title">
                        {isEditing ? 'Configure Agreement' : 'Add Vacation Agreement'}
                    </h2>
                    <p className="modal-subtitle">
                        Set policy rules, earning intervals, and usage limits.
                    </p>
                </header>

                {error && <p>{error}</p>}

                <form className="contract-modal-form" onSubmit={handleSubmit}>
                    <div className="form-row">
                        <div className="form-field">
                            <label className="field-label">Policy Title</label>
                            <input
                                type="text"
                                className="field-input"
                                required
                                value={title}
                                onChange={(e) => setTitle(e.target.value)}
                            />
                        </div>

                        <div className="form-field">
                            <label className="field-label">Unit</label>
                            <select
                                className="field-input"
                                value={unit}
                                onChange={(e) => setUnit(e.target.value)}
                            >
                                <option value="Hours">HOURS</option>
                                <option value="Days">DAYS</option>
                            </select>
                        </div>

                        <div className="form-field">
                            <label className="field-label">Rate / Month</label>
                            <input
                                type="text"
                                className="field-input"
                                required
                                value={rate}
                                onChange={(e) => setRate(e.target.value)}
                            />
                        </div>
                    </div>

                    <div className="form-row">
                        <div className="form-field">
                            <label className="field-label">Valid From</label>
                            <input
                                type="date"
                                className="field-input"
                                required
                                min={today}
                                value={validFrom}
                                onChange={(e) => setValidFrom(e.target.value)}
                            />
                        </div>

                        <div className="form-field">
                            <label className="field-label">Mandatory (Statutory)</label>
                            <select
                                className="field-input"
                                value={isMandatory ? 'true' : 'false'}
                                onChange={(e) => setIsMandatory(e.target.value === 'true')}
                            >
                                <option value="false">No</option>
                                <option value="true">Yes</option>
                            </select>
                        </div>

                        {isEditing && (
                            <div className="form-field">
                                <label className="field-label">Policy Status</label>
                                <select
                                    className="field-input"
                                    value={isOffered ? 'true' : 'false'}
                                    onChange={(e) => setIsOffered(e.target.value === 'true')}
                                >
                                    <option value="true">Offered</option>
                                    <option value="false">Disabled</option>
                                </select>
                            </div>
                        )}
                    </div>

                    <div className="form-row">
                        <div className="form-field">
                            <label className="field-label">Earning Start Day</label>
                            <input
                                type="text"
                                className="field-input"
                                value={earningStartDay}
                                onChange={(e) => setEarningStartDay(e.target.value)}
                            />
                        </div>

                        <div className="form-field">
                            <label className="field-label">Earning Start Month</label>
                            <input
                                type="text"
                                className="field-input"
                                value={earningStartMonth}
                                onChange={(e) => setEarningStartMonth(e.target.value)}
                            />
                        </div>

                        <div className="form-field">
                            <label className="field-label">Earning End Day</label>
                            <input
                                type="text"
                                className="field-input"
                                value={earningEndDay}
                                onChange={(e) => setEarningEndDay(e.target.value)}
                            />
                        </div>

                        <div className="form-field">
                            <label className="field-label">Earning End Month</label>
                            <input
                                type="text"
                                className="field-input"
                                value={earningEndMonth}
                                onChange={(e) => setEarningEndMonth(e.target.value)}
                            />
                        </div>

                        <div className="form-field">
                            <label className="field-label">End Year Offset</label>
                            <input
                                type="text"
                                className="field-input"
                                value={earningEndOffset}
                                onChange={(e) => setEarningEndOffset(e.target.value)}
                            />
                        </div>
                    </div>

                    <div className="form-row">
                        <div className="form-field">
                            <label className="field-label">Usage Start Day</label>
                            <input
                                type="text"
                                className="field-input"
                                value={usageStartDay}
                                onChange={(e) => setUsageStartDay(e.target.value)}
                            />
                        </div>

                        <div className="form-field">
                            <label className="field-label">Usage Start Month</label>
                            <input
                                type="text"
                                className="field-input"
                                value={usageStartMonth}
                                onChange={(e) => setUsageStartMonth(e.target.value)}
                            />
                        </div>

                        <div className="form-field">
                            <label className="field-label">Usage End Day</label>
                            <input
                                type="text"
                                className="field-input"
                                value={usageEndDay}
                                onChange={(e) => setUsageEndDay(e.target.value)}
                            />
                        </div>

                        <div className="form-field">
                            <label className="field-label">Usage End Month</label>
                            <input
                                type="text"
                                className="field-input"
                                value={usageEndMonth}
                                onChange={(e) => setUsageEndMonth(e.target.value)}
                            />
                        </div>

                        <div className="form-field">
                            <label className="field-label">Usage Year Offset</label>
                            <input
                                type="text"
                                className="field-input"
                                value={usageEndOffset}
                                onChange={(e) => setUsageEndOffset(e.target.value)}
                            />
                        </div>
                    </div>

                    <div className="contract-modal-actions">
                        <button
                            type="button"
                            className="btn-contract-cancel"
                            onClick={onClose}
                            disabled={submitting}
                        >
                            Cancel
                        </button>
                        <button
                            type="submit"
                            className="btn-contract-submit"
                            disabled={submitting}
                        >
                            {submitting ? 'Saving...' : isEditing ? 'Save Changes' : 'Create Policy'}
                        </button>
                    </div>
                </form>
            </div>
        </div>
    );
}