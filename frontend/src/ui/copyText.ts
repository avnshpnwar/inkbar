// Returns false when the browser forbids copying.
export async function copyText(text: string): Promise<boolean> {
  // missing on plain HTTP
  if (navigator.clipboard !== undefined) {
    try {
      await navigator.clipboard.writeText(text);

      return true;
    } catch {
      // not allowed; the older way below may still work
    }
  }

  return copyWithEvent(text);
}

// Answers the browser's own copy event, so nothing has to be selected or focused.
function copyWithEvent(text: string): boolean {
  let isCopied = false;

  const handleCopy = (event: ClipboardEvent) => {
    event.clipboardData?.setData('text/plain', text);
    event.preventDefault();
    event.stopImmediatePropagation();
    isCopied = true;
  };

  document.addEventListener('copy', handleCopy, { capture: true });

  try {
    document.execCommand('copy');
  } finally {
    document.removeEventListener('copy', handleCopy, { capture: true });
  }

  return isCopied;
}
