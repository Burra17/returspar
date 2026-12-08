import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import App from './App'

describe('App', () => {
  it('visar appens namn', () => {
    render(<App />)

    expect(screen.getByRole('heading', { name: 'Returspår' })).toBeInTheDocument()
  })
})
