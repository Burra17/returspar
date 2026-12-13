import { useId, type ReactNode } from 'react'

type ControlProps = {
  id: string
  'aria-invalid': true | undefined
  'aria-describedby': string | undefined
}

// Etikett, hjälptext, fel och kopplingen mellan dem för ett fält. Själva kontrollen (input eller select) får
// sina attribut av Field, så att hjälptexten och felet alltid läses upp tillsammans med fältet.
export function Field({
  label,
  hint,
  error,
  children,
}: {
  label: string
  // Visas under fältet och syns hela tiden, till skillnad från en placeholder (#89).
  hint?: string
  error: string | undefined
  children: (props: ControlProps) => ReactNode
}) {
  const id = useId()
  const hintId = `${id}-hint`
  const errorId = `${id}-error`
  // Felet läses upp först, sedan hjälptexten.
  const describedBy = [error && errorId, hint && hintId].filter(Boolean).join(' ')
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      {children({
        id,
        'aria-invalid': error ? true : undefined,
        'aria-describedby': describedBy || undefined,
      })}
      {/* Under fältet, så att fält bredvid varandra hamnar på samma höjd oavsett hjälptextens längd. */}
      {hint && (
        <p id={hintId} className="field-hint">
          {hint}
        </p>
      )}
      {error && (
        <p id={errorId} className="field-error">
          {error}
        </p>
      )}
    </div>
  )
}
