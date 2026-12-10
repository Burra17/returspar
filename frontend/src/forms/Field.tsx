import { useId, type ReactNode } from 'react'

type ControlProps = {
  id: string
  'aria-invalid': true | undefined
  'aria-describedby': string | undefined
}

// Etikett, fel och kopplingen mellan dem för ett fält. Själva kontrollen (input eller select) får sina
// attribut av Field, så att felet alltid läses upp tillsammans med fältet.
export function Field({
  label,
  error,
  children,
}: {
  label: string
  error: string | undefined
  children: (props: ControlProps) => ReactNode
}) {
  const id = useId()
  const errorId = `${id}-error`
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      {children({
        id,
        'aria-invalid': error ? true : undefined,
        'aria-describedby': error ? errorId : undefined,
      })}
      {error && (
        <p id={errorId} className="field-error">
          {error}
        </p>
      )}
    </div>
  )
}
