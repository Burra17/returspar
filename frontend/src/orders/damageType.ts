// Skadetyperna i ett beslut. API:t skickar namnen på engelska, som enumen i backenden.
export const damageTypeValues = ['Cracking', 'Corrosion', 'Wear', 'Overheating', 'Other'] as const

export type DamageType = (typeof damageTypeValues)[number]

// Record över alla skadetyper: kompilatorn säger till om en ny typ saknar svensk text.
const labels: Record<DamageType, string> = {
  Cracking: 'Sprickbildning',
  Corrosion: 'Korrosion',
  Wear: 'Slitage',
  Overheating: 'Överhettning',
  Other: 'Annat',
}

// Valen i inspektionen, i den ordning de visas.
export const damageTypes = damageTypeValues.map((value) => ({ value, label: labels[value] }))

const isKnown = (type: string): type is DamageType => type in labels

// En okänd typ, till exempel från en nyare backend, visas med sitt engelska namn hellre än inte alls.
export const damageTypeLabel = (type: string) => (isKnown(type) ? labels[type] : type)
