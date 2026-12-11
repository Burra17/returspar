const kilos = new Intl.NumberFormat('sv-SE', { minimumFractionDigits: 1, maximumFractionDigits: 1 })

// 14 blir "14,0 kg".
export const formatKg = (kg: number) => `${kilos.format(kg)} kg`
