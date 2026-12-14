import { useState, useEffect } from 'react';
import { useBackdropDismiss } from '../hooks/useBackdropDismiss';
import '../css/modal.css';

export interface VacationPeriodOption {
    id: string;
    periodRange: string;
    hoursAvailable: number;
    type?: string;
}

interface TransferVacationModalProps {
    isOpen: boolean;
    periods: VacationPeriodOption[];
    fte?: number;
    onClose: () => void;
    onTransfer: (data: { fromId: string; toId: string; hours: number }) => Promise<void> | void;
}

export function TransferVacationModal({
                                          isOpen,
                                          periods,
                                          fte = 1.0,
                                          onClose,
                                          onTransfer,
                                      }: TransferVacationModalProps) {
    const [fromId, setFromId] = useState<string>('');
    const [toId, setToId] = useState<string>('');
    const [hoursInput, setHoursInput] = useState<string>('');
    const [isSubmitting, setIsSubmitting] = useState(false);

    const legalMaxHours = Math.round(fte * 37 * 100) / 100;

    useEffect(() => {
        const defaultFrom = periods[0];
        if (!isOpen || !defaultFrom) return;

        const matchingTo = periods.find(
            (p) => p.id !== defaultFrom.id && (!defaultFrom.type || p.type === defaultFrom.type)
        ) ?? periods.find((p) => p.id !== defaultFrom.id);

        setFromId(defaultFrom.id);
        setToId(matchingTo?.id ?? '');

        const initialHours = Math.min(defaultFrom.hoursAvailable, legalMaxHours);
        setHoursInput(initialHours > 0 ? String(Math.round(initialHours * 100) / 100) : '');
    }, [isOpen, periods, legalMaxHours]);

    // Register backdrop mousedown/click handlers unconditionally before any early return (Rules of Hooks).
    // Pass isSubmitting as disabled so backdrop clicks cannot dismiss while transfer is in flight.
    const backdropHandlers = useBackdropDismiss(onClose, isSubmitting);

    if (!isOpen) return null;

    const selectedFrom = periods.find((p) => p.id === fromId);
    const availableInSource = selectedFrom?.hoursAvailable ?? 0;
    const maxTransferable = Math.round(Math.min(availableInSource, legalMaxHours) * 100) / 100;
    const exceedsOneWeekRemaining = availableInSource > legalMaxHours;

    const parsedHours = Number(hoursInput);
    const isValidHours =
        hoursInput.trim() !== '' &&
        !Number.isNaN(parsedHours) &&
        parsedHours > 0 &&
        parsedHours <= maxTransferable;

    const handleSelectFrom = (period: VacationPeriodOption) => {
        setFromId(period.id);

        const currentTo = periods.find((p) => p.id === toId);
        const isCurrentToInvalid =
            !currentTo ||
            currentTo.id === period.id ||
            (period.type && currentTo.type && currentTo.type !== period.type);

        if (isCurrentToInvalid) {
            const alternative =
                periods.find((p) => p.id !== period.id && (!period.type || p.type === period.type)) ??
                periods.find((p) => p.id !== period.id);
            setToId(alternative?.id ?? '');
        }

        const suggested = Math.min(period.hoursAvailable, legalMaxHours);
        setHoursInput(suggested > 0 ? String(Math.round(suggested * 100) / 100) : '');
    };

    const handleSubmit = async (e: React.FormEvent) => {
        e.preventDefault();
        if (!fromId || !toId || fromId === toId || !isValidHours || isSubmitting) return;

        try {
            setIsSubmitting(true);
            await onTransfer({ fromId, toId, hours: parsedHours });
        } finally {
            setIsSubmitting(false);
        }
    };

    return (
        // Spread onMouseDown and onClick so only direct backdrop clicks dismiss the modal
        <div
            className="transfer-modal-backdrop"
            {...backdropHandlers}
            role="presentation"
        >
            {/* stopPropagation is unnecessary because e.target === e.currentTarget ignores child events */}
            <div
                className="transfer-modal-card"
                role="dialog"
                aria-modal="true"
                aria-labelledby="transfer-modal-title"
            >
                <button
                    type="button"
                    className="transfer-close-btn"
                    onClick={onClose}
                    disabled={isSubmitting}
                    aria-label="Close dialog"
                >
                    ✕
                </button>

                {/* Top Calendar Icon Badge */}
                <div className="transfer-avatar-wrapper">
                    <span className="transfer-avatar-icon">📅</span>
                </div>

                {/* Header */}
                <div className="transfer-modal-header">
                    <span className="transfer-eyebrow">VACATION BANK</span>
                    <h2 id="transfer-modal-title" className="transfer-modal-title">
                        Transfer vacation days
                    </h2>
                </div>

                {/* Form */}
                <form className="transfer-form" onSubmit={handleSubmit}>
                    <div className="transfer-columns-grid">
                        {/* Column 1: TRANSFER FROM */}
                        <div className="transfer-column">
                            <span className="transfer-column-label">TRANSFER FROM</span>
                            <div className="transfer-options-list">
                                {periods.map((period) => {
                                    const isSelected = fromId === period.id;
                                    return (
                                        <label
                                            key={period.id}
                                            className={`transfer-option-card ${isSelected ? 'selected' : ''}`}
                                        >
                                            <input
                                                type="radio"
                                                name="transfer-from"
                                                value={period.id}
                                                checked={isSelected}
                                                disabled={isSubmitting}
                                                onChange={() => handleSelectFrom(period)}
                                                className="transfer-radio-input"
                                            />
                                            <span className="custom-radio-mark" />
                                            <div className="option-text-group">
                                                <span className="option-period-range">{period.periodRange}</span>
                                                <span className="option-hours-count">
                                                    {period.type ? `${period.type} · ` : ''}
                                                    {Math.round(period.hoursAvailable * 100) / 100} hours available
                                                </span>
                                            </div>
                                        </label>
                                    );
                                })}
                            </div>
                        </div>

                        {/* Column 2: TRANSFER TO */}
                        <div className="transfer-column">
                            <span className="transfer-column-label">TRANSFER TO</span>
                            <div className="transfer-options-list">
                                {periods.map((period) => {
                                    const isSelected = toId === period.id;
                                    const isDifferentAgreement =
                                        Boolean(selectedFrom?.type && period.type && selectedFrom.type !== period.type);
                                    const isDisabled = fromId === period.id || isDifferentAgreement || isSubmitting;

                                    return (
                                        <label
                                            key={period.id}
                                            className={`transfer-option-card ${isSelected ? 'selected' : ''} ${
                                                isDisabled ? 'disabled' : ''
                                            }`}
                                        >
                                            <input
                                                type="radio"
                                                name="transfer-to"
                                                value={period.id}
                                                checked={isSelected}
                                                disabled={isDisabled}
                                                onChange={() => setToId(period.id)}
                                                className="transfer-radio-input"
                                            />
                                            <span className="custom-radio-mark" />
                                            <div className="option-text-group">
                                                <span className="option-period-range">{period.periodRange}</span>
                                                <span className="option-hours-count">
                                                    {period.type ? `${period.type} · ` : ''}
                                                    {Math.round(period.hoursAvailable * 100) / 100} hours available
                                                </span>
                                            </div>
                                        </label>
                                    );
                                })}
                            </div>
                        </div>
                    </div>

                    {/* Number of Hours Input */}
                    <div className="transfer-number-group">
                        <label htmlFor="transfer-hours-input" className="transfer-column-label">
                            NUMBER OF HOURS (MAX {maxTransferable}H)
                        </label>
                        <input
                            id="transfer-hours-input"
                            type="number"
                            step="0.01"
                            min={0.01}
                            max={maxTransferable > 0 ? maxTransferable : undefined}
                            value={hoursInput}
                            disabled={isSubmitting || maxTransferable <= 0}
                            onChange={(e) => setHoursInput(e.target.value)}
                            className="transfer-number-input"
                            required
                        />
                        <span style={{ fontSize: '0.8rem', opacity: 0.75, marginTop: '4px', display: 'block' }}>
                            5-day statutory limit at {fte} FTE: {legalMaxHours}h.
                        </span>
                        {exceedsOneWeekRemaining && (
                            <span style={{ fontSize: '0.8rem', color: '#b45309', marginTop: '4px', display: 'block' }}>
                                Note: More than {legalMaxHours}h remains unspent in this period. Under § 21, the first 4 weeks must be taken before transferring.
                            </span>
                        )}
                    </div>

                    {/* Footer Buttons */}
                    <div className="transfer-modal-actions">
                        <button
                            type="button"
                            className="btn-transfer-cancel"
                            onClick={onClose}
                            disabled={isSubmitting}
                        >
                            CANCEL
                        </button>
                        <button
                            type="submit"
                            className="btn-transfer-submit"
                            disabled={!fromId || !toId || fromId === toId || !isValidHours || isSubmitting}
                        >
                            <span>✓</span>
                            <span>{isSubmitting ? 'TRANSFERRING...' : 'TRANSFER HOURS'}</span>
                        </button>
                    </div>
                </form>
            </div>
        </div>
    );
}