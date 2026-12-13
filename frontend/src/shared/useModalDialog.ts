import { useEffect, useLayoutEffect, useRef } from "react";

/**
 * Abre el <dialog> con showModal(): el navegador atrapa el foco dentro y deja inerte el resto de la página.
 * Un clic sobre el fondo oscurecido llama a onDismiss. Escape lo atiende cada diálogo con su propio manejador.
 */
export function useModalDialog(onDismiss: () => void) {
  const ref = useRef<HTMLDialogElement>(null);

  // Se cierra antes de que React retire el nodo para que el navegador devuelva el foco a donde estaba.
  useLayoutEffect(() => {
    const dialog = ref.current;
    if (dialog && !dialog.open) dialog.showModal();
    return () => dialog?.close();
  }, []);

  useEffect(() => {
    const dialog = ref.current;
    if (!dialog) return;
    const onCancel = (event: Event) => event.preventDefault();
    const onClick = (event: MouseEvent) => {
      if (event.target !== dialog) return;
      const box = dialog.getBoundingClientRect();
      const inside =
        event.clientX >= box.left &&
        event.clientX <= box.right &&
        event.clientY >= box.top &&
        event.clientY <= box.bottom;
      if (!inside) onDismiss();
    };
    dialog.addEventListener("cancel", onCancel);
    dialog.addEventListener("click", onClick);
    return () => {
      dialog.removeEventListener("cancel", onCancel);
      dialog.removeEventListener("click", onClick);
    };
  }, [onDismiss]);

  return ref;
}
