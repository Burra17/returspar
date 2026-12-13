import type { ReactNode } from 'react'
import { Link } from 'react-router'

// Länken tillbaka överst i en vy (#89, #91). Pilen läses inte upp, bara texten.
export function BackLink({ to, children }: { to: string; children: ReactNode }) {
  return (
    <Link to={to} className="back-link">
      <span aria-hidden="true">← </span>
      {children}
    </Link>
  )
}
