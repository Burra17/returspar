// Datum och tid för ett steg: 10 dec 14:30. Månaden skrivs utan punkt, så som i resten av appen.
export function formatDateTime(iso: string) {
  const date = new Date(iso)
  const day = date.toLocaleDateString('sv-SE', { day: 'numeric', month: 'short' }).replace('.', '')
  const time = date.toLocaleTimeString('sv-SE', { hour: '2-digit', minute: '2-digit' })
  return `${day} ${time}`
}

// En månad som yyyy-MM: "dec 2026", eller "december 2026" i löptext.
export function formatMonth(month: string, length: 'short' | 'long' = 'short') {
  const [year, number] = month.split('-').map(Number)
  return new Date(year, number - 1, 1)
    .toLocaleDateString('sv-SE', { month: length, year: 'numeric' })
    .replace('.', '')
}
