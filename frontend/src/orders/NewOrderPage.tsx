import { useMutation, useQuery } from '@tanstack/react-query'
import { useId, useState, type FormEvent, type ReactNode } from 'react'
import { Link, useNavigate } from 'react-router'
import { ApiError, type FieldErrors } from '../api/client'
import { useAuth } from '../auth/auth'

type BearingType = { id: number; name: string }
type Row = { key: number; bearingTypeId: string; size: string; serialNumber: string }
type OrderForm = { contactPerson: string; customerReference: string; rows: Row[] }

let nextKey = 0
const emptyRow = (): Row => ({ key: nextKey++, bearingTypeId: '', size: '', serialNumber: '' })

// Vy 7 Ny returorder (US-1.1). Formuläret kontrollerar inget själv: API:t avgör vad som är fel,
// och felen visas vid fältet eller raden de gäller. Då finns reglerna bara på ett ställe.
export function NewOrderPage() {
  const { authFetch } = useAuth()
  const navigate = useNavigate()
  const [contactPerson, setContactPerson] = useState('')
  const [customerReference, setCustomerReference] = useState('')
  const [rows, setRows] = useState<Row[]>(() => [emptyRow()])

  const bearingTypes = useQuery({
    queryKey: ['bearing-types'],
    queryFn: () => authFetch<BearingType[]>('/api/bearing-types'),
  })

  const submitOrder = useMutation({
    mutationFn: (form: OrderForm) =>
      authFetch<{ id: number; orderNumber: string }>('/api/orders', {
        method: 'POST',
        body: {
          contactPerson: form.contactPerson,
          customerReference: form.customerReference,
          bearings: form.rows.map((r) => ({
            bearingTypeId: Number(r.bearingTypeId),
            size: r.size,
            serialNumber: r.serialNumber,
          })),
        },
      }),
    onSuccess: (created) => navigate('/ordrar', { state: { createdOrderNumber: created.orderNumber } }),
  })

  const errors: FieldErrors = submitOrder.error instanceof ApiError ? submitOrder.error.errors : {}
  const orderErrors = [...(errors[''] ?? []), ...(errors.bearings ?? [])]
  const requestError =
    submitOrder.isError && Object.keys(errors).length === 0 ? errorMessage(submitOrder.error) : null

  // API:t anger raden med dess plats i listan som skickades. Felet hittas via radens nyckel, så att det
  // följer med raden om kunden tar bort en rad ovanför innan nästa försök.
  const sentKeys = submitOrder.variables?.rows.map((r) => r.key) ?? []
  const rowError = (key: number, field: keyof Omit<Row, 'key'>) => {
    const sentIndex = sentKeys.indexOf(key)
    return sentIndex < 0 ? undefined : errors[`bearings[${sentIndex}].${field}`]?.[0]
  }

  function updateRow(key: number, change: Partial<Row>) {
    setRows((current) => current.map((r) => (r.key === key ? { ...r, ...change } : r)))
  }

  function handleSubmit(event: FormEvent) {
    event.preventDefault()
    submitOrder.mutate({ contactPerson, customerReference, rows })
  }

  return (
    <main>
      <h1>Ny returorder</h1>

      <form onSubmit={handleSubmit} noValidate className="order-form">
        <Field label="Kontaktperson" error={errors.contactPerson?.[0]}>
          {(props) => (
            <input
              {...props}
              autoComplete="name"
              value={contactPerson}
              onChange={(e) => setContactPerson(e.target.value)}
            />
          )}
        </Field>
        <Field label="Er referens (frivillig)" error={errors.customerReference?.[0]}>
          {(props) => (
            <input
              {...props}
              value={customerReference}
              onChange={(e) => setCustomerReference(e.target.value)}
            />
          )}
        </Field>

        {rows.map((row, index) => (
          <fieldset key={row.key} className="bearing-row">
            <legend>Lager {index + 1}</legend>
            <Field label="Lagertyp" error={rowError(row.key, 'bearingTypeId')}>
              {(props) => (
                <select
                  {...props}
                  value={row.bearingTypeId}
                  onChange={(e) => updateRow(row.key, { bearingTypeId: e.target.value })}
                >
                  <option value="">Välj lagertyp</option>
                  {(bearingTypes.data ?? []).map((t) => (
                    <option key={t.id} value={t.id}>
                      {t.name}
                    </option>
                  ))}
                </select>
              )}
            </Field>
            <Field label="Storlek" error={rowError(row.key, 'size')}>
              {(props) => (
                <input
                  {...props}
                  value={row.size}
                  onChange={(e) => updateRow(row.key, { size: e.target.value })}
                />
              )}
            </Field>
            <Field label="Serienummer" error={rowError(row.key, 'serialNumber')}>
              {(props) => (
                <input
                  {...props}
                  value={row.serialNumber}
                  onChange={(e) => updateRow(row.key, { serialNumber: e.target.value })}
                />
              )}
            </Field>
            <button
              type="button"
              onClick={() => setRows((current) => current.filter((r) => r.key !== row.key))}
            >
              Ta bort
            </button>
          </fieldset>
        ))}

        <button type="button" onClick={() => setRows((current) => [...current, emptyRow()])}>
          Lägg till lager
        </button>

        {bearingTypes.isError && <p role="alert">Kunde inte hämta lagertyperna. Ladda om sidan.</p>}
        {(orderErrors.length > 0 || requestError) && (
          <div role="alert">
            {orderErrors.map((message) => (
              <p key={message}>{message}</p>
            ))}
            {requestError && <p>{requestError}</p>}
          </div>
        )}

        <div className="form-actions">
          <button type="submit" disabled={submitOrder.isPending}>
            {submitOrder.isPending ? 'Skickar…' : 'Skicka order'}
          </button>
          <Link to="/ordrar">Avbryt</Link>
        </div>
      </form>
    </main>
  )
}

type ControlProps = {
  id: string
  'aria-invalid': true | undefined
  'aria-describedby': string | undefined
}

// Etikett, fel och kopplingen mellan dem för ett fält. Själva kontrollen (input eller select) får sina
// attribut av Field, så att felet alltid läses upp tillsammans med fältet.
function Field({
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

function errorMessage(error: Error) {
  if (error instanceof ApiError) {
    if (error.status < 500 && error.detail) return error.detail
    return 'Något gick fel. Försök igen.'
  }
  return 'Kunde inte nå servern. Försök igen om en stund.'
}
