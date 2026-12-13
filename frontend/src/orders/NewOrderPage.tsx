import { useMutation, useQuery } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { ApiError, errorMessage, type FieldErrors } from '../api/client'
import { useAuth } from '../auth/auth'
import { Field } from '../forms/Field'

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
          <fieldset key={row.key} className="bearing-card">
            <legend>Lager {index + 1}</legend>
            <button
              type="button"
              className="button-danger-text bearing-card-remove"
              onClick={() => setRows((current) => current.filter((r) => r.key !== row.key))}
            >
              Ta bort
            </button>
            <div className="bearing-fields">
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
              <Field
                label="Storlek"
                hint="Innerdiameter × ytterdiameter × bredd, till exempel 25x52x15 mm"
                error={rowError(row.key, 'size')}
              >
                {(props) => (
                  <input
                    {...props}
                    value={row.size}
                    onChange={(e) => updateRow(row.key, { size: e.target.value })}
                  />
                )}
              </Field>
              <Field
                label="Serienummer"
                hint="Står på lagret, till exempel NV-D201"
                error={rowError(row.key, 'serialNumber')}
              >
                {(props) => (
                  <input
                    {...props}
                    value={row.serialNumber}
                    onChange={(e) => updateRow(row.key, { serialNumber: e.target.value })}
                  />
                )}
              </Field>
            </div>
          </fieldset>
        ))}

        <button
          type="button"
          className="button-secondary add-bearing"
          onClick={() => setRows((current) => [...current, emptyRow()])}
        >
          <span aria-hidden="true">+</span> Lägg till lager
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
          <Link to="/ordrar" className="button button-secondary">
            Avbryt
          </Link>
        </div>
      </form>
    </main>
  )
}
