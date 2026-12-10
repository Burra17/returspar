// Lagrets status på svenska, som i statusflödet i docs/06. API:t skickar namnen på engelska.
const labels: Record<string, string> = {
  Registered: 'Registrerad',
  Received: 'Mottagen',
  Inspected: 'Inspekterad',
  InProgress: 'Under arbete',
  ReturnedToCustomer: 'Skickad tillbaka',
  Scrapped: 'Skrotad',
  Missing: 'Saknas',
}

export const statusLabel = (status: string) => labels[status] ?? status
