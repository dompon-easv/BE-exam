import { useRef, type MouseEvent } from 'react';

/**
 * Reusable React hook that closes a modal only when a pointer gesture
 * both starts (mousedown) and finishes (click) directly on the backdrop element.
 * Prevents accidental dismissal when dragging a text selection outside the modal card.
 */
export function useBackdropDismiss(onClose: () => void, disabled = false) {
    // Mutable ref persisting across renders without causing re-renders.
    // Tracks whether the current mouse press originated directly on the backdrop.
    const mouseDownOnBackdropRef = useRef(false);

    // Captures initial pointer press target.
    // e.target is the deepest DOM node pressed; e.currentTarget is the backdrop owning this listener.
    // Sets the flag to true only when the press began directly on the backdrop, never on a child input/card.
    const onMouseDown = (e: MouseEvent<HTMLElement>) => {
        mouseDownOnBackdropRef.current = e.target === e.currentTarget;
    };

    // Runs when the browser dispatches synthetic click on the lowest common ancestor of mousedown and mouseup.
    const onClick = (e: MouseEvent<HTMLElement>) => {
        // Read and immediately reset the flag so previous gestures cannot affect later clicks.
        const startedOnBackdrop = mouseDownOnBackdropRef.current;
        mouseDownOnBackdropRef.current = false;

        // Block dismissal when explicitly disabled (for example, while an async request is in flight).
        if (disabled) return;

        // Dismiss only if both mousedown and click resolved directly on the backdrop element.
        if (startedOnBackdrop && e.target === e.currentTarget) {
            onClose();
        }
    };

    // Return event handler props ready to spread onto the modal backdrop container.
    return { onMouseDown, onClick };
}
