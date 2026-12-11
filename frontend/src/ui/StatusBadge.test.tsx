import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { StatusBadge } from './StatusBadge'

// #87: status som färgad etikett, alltid med text så att den inte bara bärs av färgen.
describe('StatusBadge', () => {
  it('visar den svenska texten', () => {
    render(<StatusBadge status="Scrapped" />)

    expect(screen.getByText('Skrotad')).toBeInTheDocument()
  })

  it('visar antalet fore texten nar det finns', () => {
    render(<StatusBadge status="Received" count={3} />)

    expect(screen.getByText('3 Mottagen')).toBeInTheDocument()
  })

  it('okand status visas med sitt namn', () => {
    render(<StatusBadge status="Polished" />)

    expect(screen.getByText('Polished')).toBeInTheDocument()
  })
})
