// Excalidraw ignores Ctrl+V while something outside of it has the focus. Closing one of
// our own messages would otherwise leave the focus nowhere.
export function focusEditor() {
  document.querySelector<HTMLElement>('.excalidraw-container')?.focus();
}
