import { useEffect } from "react";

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
}: ConfirmDialogProps) {
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        onCancel();
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [onCancel]);

  return (
    <div className="modal-backdrop">
      <button type="button" className="backdrop-dismiss" aria-label="Cancelar" tabIndex={-1} onClick={onCancel} />
      <div className="modal card confirm" role="dialog" aria-modal="true" aria-labelledby="confirm-title">
        <p className="eyebrow">Confirmación</p>
        <h2 id="confirm-title">{title}</h2>
        <p>{message}</p>
        <div className="row-actions">
          <button type="button" onClick={onConfirm} disabled={pending}>
            {pending ? "Eliminando..." : confirmLabel}
          </button>
          <button type="button" className="ghost" onClick={onCancel} disabled={pending}>
            Cancelar
          </button>
        </div>
      </div>
    </div>
  );
}
