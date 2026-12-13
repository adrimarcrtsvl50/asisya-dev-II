import { useEffect, useLayoutEffect, useRef } from "react";
import { useModalDialog } from "./useModalDialog";

type ConfirmDialogProps = {
  title: string;
  message: string;
  confirmLabel: string;
  pending?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
};

export function ConfirmDialog({
  title,
  message,
  confirmLabel,
  pending = false,
  onConfirm,
  onCancel
}: Readonly<ConfirmDialogProps>) {
  const dialogRef = useModalDialog(onCancel);
  const cancelRef = useRef<HTMLButtonElement>(null);
  // El foco empieza en Cancelar: un Enter despistado no debe borrar nada.
  useLayoutEffect(() => cancelRef.current?.focus(), []);
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") onCancel();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [onCancel]);
  return (
    <dialog ref={dialogRef} className="modal card confirm" aria-labelledby="confirm-title">
      <div className="confirm-head">
        <span className="confirm-icon" aria-hidden="true">
          <svg viewBox="0 0 24 24" width="22" height="22">
            <path
              d="M12 3.5 2.5 20h19L12 3.5Z"
              fill="none"
              stroke="currentColor"
              strokeWidth="1.8"
              strokeLinejoin="round"
            />
            <path d="M12 10v4.5" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
            <circle cx="12" cy="17.2" r="1.1" fill="currentColor" />
          </svg>
        </span>
        <div>
          <p className="eyebrow">Confirmación</p>
          <h2 id="confirm-title">{title}</h2>
        </div>
      </div>
      <p className="confirm-message">{message}</p>
      <div className="row-actions confirm-actions">
        <button type="button" className="danger" onClick={onConfirm} disabled={pending}>
          {pending ? "Eliminando..." : confirmLabel}
        </button>
        <button ref={cancelRef} type="button" className="ghost" onClick={onCancel} disabled={pending}>
          Cancelar
        </button>
      </div>
    </dialog>
  );
}
