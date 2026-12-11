// Beslutet om ett lager. API:t skickar namnen på engelska, som enumen i backenden.
export const outcomeValues = ['Refurbish', 'Repair', 'Scrap'] as const

export type Outcome = (typeof outcomeValues)[number]

// Record över alla beslut: kompilatorn säger till om ett nytt beslut saknar svensk text.
const labels: Record<Outcome, string> = {
  Refurbish: 'Renovera',
  Repair: 'Reparera',
  Scrap: 'Skrota',
}

// Valen i inspektionen, i den ordning de visas.
export const outcomes = outcomeValues.map((value) => ({ value, label: labels[value] }))

const isKnown = (outcome: string): outcome is Outcome => outcome in labels

// Ett okänt beslut, till exempel från en nyare backend, visas med sitt engelska namn hellre än inte alls.
export const outcomeLabel = (outcome: string) => (isKnown(outcome) ? labels[outcome] : outcome)
