// Datum och tid för ett steg: 10 dec 14:30. Månaden skrivs utan punkt, så som i resten av appen.
export function formatDateTime(iso: string) {
  const date = new Date(iso)
  const day = date.toLocaleDateString('sv-SE', { day: 'numeric', month: 'short' }).replace('.', '')
  const time = date.toLocaleTimeString('sv-SE', { hour: '2-digit', minute: '2-digit' })
  return `${day} ${time}`
}
