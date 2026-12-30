/** Gives the browser a file to save. */
export function saveFile(content: Blob, name: string) {
  const url = URL.createObjectURL(content);
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  link.click();
  // (some browsers begin to read it only after this turn)
  setTimeout(() => URL.revokeObjectURL(url), 60000);
}
