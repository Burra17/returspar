import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router'
import { ApiError, errorMessage, type FieldErrors } from '../api/client'
import { useAuth } from '../auth/auth'
import { Field } from '../forms/Field'
import { bearingHints } from '../orders/bearingHints'
import { type BearingStatus } from '../orders/status'
import { BackLink } from '../ui/BackLink'
import { Loading } from '../ui/Loading'
import { StatusBadge } from '../ui/StatusBadge'

type BearingType = { id: number; name: string }
type ReceivingBearing = {
  id: number
  bearingTypeName: string
  size: string
  serialNumber: string
  status: BearingStatus
  receiptComment: string | null
}
type ReceivingOrder = {
  id: number
  orderNumber: string
  customerName: string
  contactPerson: string
  customerReference: string | null
  receivedAt: string | null
  bearings: ReceivingBearing[]
}
type ExtraRow = { key: number; bearingTypeId: string; size: string; serialNumber: string; comment: string }
type Receipt = { receivedIds: number[]; extras: ExtraRow[] }

let nextKey = 0
const emptyExtra = (): ExtraRow => ({
  key: nextKey++,
  bearingTypeId: '',
  size: '',
  serialNumber: '',
  comment: '',
})

const formatTime = (iso: string) =>
  new Date(iso).toLocaleString('sv-SE', { dateStyle: 'short', timeStyle: 'short' })

// Vy 3 Ordervy i teknikerns läge (US-2.1, UC-2). Teknikern bockar av lagren som finns i paketet. Resten
// blir Saknas när mottagningen bekräftas. Som på ordersidan avgör API:t vad som är fel, och felen visas
// vid fältet.
export function ReceivingPage() {
  const { orderNumber = '' } = useParams()
  const { authFetch } = useAuth()
  const queryClient = useQueryClient()
  const queryKey = ['receiving', orderNumber]
  const [checked, setChecked] = useState<Set<number>>(() => new Set())
  const [extras, setExtras] = useState<ExtraRow[]>([])

  const order = useQuery({
    queryKey,
    queryFn: () => authFetch<ReceivingOrder>(`/api/orders/by-number/${encodeURIComponent(orderNumber)}`),
  })

  const bearingTypes = useQuery({
    queryKey: ['bearing-types'],
    queryFn: () => authFetch<BearingType[]>('/api/bearing-types'),
  })

  const confirm = useMutation({
    mutationFn: (receipt: Receipt) =>
      authFetch<ReceivingOrder>(`/api/orders/${order.data!.id}/receive`, {
        method: 'POST',
        body: {
          receivedBearingIds: receipt.receivedIds,
          extraBearings: receipt.extras.map((e) => ({
            bearingTypeId: Number(e.bearingTypeId),
            size: e.size,
            serialNumber: e.serialNumber,
            comment: e.comment,
          })),
        },
      }),
    onSuccess: (received) => {
      queryClient.setQueryData(queryKey, received)
      setExtras([])
    },
    // 409: en annan tekniker hann först. Hämta ordern igen så att sidan visar det som gäller nu.
    onError: (error) => {
      if (error instanceof ApiError && error.status === 409) {
        void queryClient.invalidateQueries({ queryKey })
      }
    },
  })

  const errors: FieldErrors = confirm.error instanceof ApiError ? confirm.error.errors : {}
  const formErrors = [
    ...(errors[''] ?? []),
    ...(errors.receivedBearingIds ?? []),
    ...(errors.extraBearings ?? []),
  ]
  const requestError =
    confirm.isError && Object.keys(errors).length === 0 ? errorMessage(confirm.error) : null

  // Felet hittas via radens nyckel, så att det följer med raden om en rad ovanför tas bort (som på ordersidan).
  const sentKeys = confirm.variables?.extras.map((e) => e.key) ?? []
  const extraError = (key: number, field: keyof Omit<ExtraRow, 'key'>) => {
    const sentIndex = sentKeys.indexOf(key)
    return sentIndex < 0 ? undefined : errors[`extraBearings[${sentIndex}].${field}`]?.[0]
  }

  function toggle(id: number) {
    setChecked((current) => {
      const next = new Set(current)
      if (!next.delete(id)) next.add(id)
      return next
    })
  }

  function updateExtra(key: number, change: Partial<ExtraRow>) {
    setExtras((current) => current.map((e) => (e.key === key ? { ...e, ...change } : e)))
  }

  function handleSubmit(event: FormEvent) {
    event.preventDefault()
    const receivedIds = (order.data?.bearings ?? []).filter((b) => checked.has(b.id)).map((b) => b.id)
    confirm.mutate({ receivedIds, extras })
  }

  const back = <BackLink to="/arbetsko">Tillbaka till arbetskön</BackLink>

  if (order.isPending)
    return (
      <main>
        {back}
        <Loading text="Hämtar ordern…" />
      </main>
    )

  if (order.isError) {
    const notFound = order.error instanceof ApiError && order.error.status === 404
    return (
      <main>
        {back}
        <h1>Ta emot {orderNumber}</h1>
        <p role="alert">{notFound ? 'Ingen order med det numret' : errorMessage(order.error)}</p>
      </main>
    )
  }

  const current = order.data
  const isReceived = current.receivedAt !== null
  const count = (status: BearingStatus) => current.bearings.filter((b) => b.status === status).length
  const missing = count('Missing')

  return (
    <main>
      {back}
      <h1>Ta emot {current.orderNumber}</h1>
      <dl className="order-facts surface">
        <dt>Kund</dt>
        <dd>{current.customerName}</dd>
        <dt>Kontaktperson</dt>
        <dd>{current.contactPerson}</dd>
        {current.customerReference && (
          <>
            <dt>Referens</dt>
            <dd>{current.customerReference}</dd>
          </>
        )}
      </dl>

      {/* Gul när något saknas, eftersom det är en avvikelse som kunden behöver få veta om (#91). */}
      {confirm.isSuccess && (
        <p role="status" className={missing > 0 ? 'notice-warning' : 'notice-success'}>
          {count('Received')} mottagna, {missing} saknas
        </p>
      )}
      {isReceived && <p>Ordern togs emot {formatTime(current.receivedAt!)}.</p>}
      {(formErrors.length > 0 || requestError) && (
        <div role="alert">
          {formErrors.map((message) => (
            <p key={message}>{message}</p>
          ))}
          {requestError && <p>{requestError}</p>}
        </div>
      )}

      <form onSubmit={handleSubmit} noValidate className="order-form">
        <div className="table-scroll">
          <table className="order-table">
            <thead>
              <tr>
                {!isReceived && <th>Finns i paketet</th>}
                <th>Lagertyp</th>
                <th>Storlek</th>
                <th>Serienummer</th>
                <th>Status</th>
                <th>Kommentar</th>
              </tr>
            </thead>
            <tbody>
              {current.bearings.map((b) => (
                <tr key={b.id}>
                  {!isReceived && (
                    <td>
                      <input
                        type="checkbox"
                        aria-label={`Finns i paketet: ${b.serialNumber}`}
                        checked={checked.has(b.id)}
                        onChange={() => toggle(b.id)}
                      />
                    </td>
                  )}
                  <td>{b.bearingTypeName}</td>
                  <td>{b.size}</td>
                  <td>{b.serialNumber}</td>
                  <td>
                    <StatusBadge status={b.status} />
                  </td>
                  <td>{b.receiptComment}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        {!isReceived && (
          <>
            {extras.map((extra, index) => (
              <fieldset key={extra.key} className="bearing-card">
                <legend>Extra lager {index + 1}</legend>
                <button
                  type="button"
                  className="button-danger-text bearing-card-remove"
                  onClick={() => setExtras((rows) => rows.filter((e) => e.key !== extra.key))}
                >
                  Ta bort
                </button>
                <div className="bearing-fields">
                  <Field label="Lagertyp" error={extraError(extra.key, 'bearingTypeId')}>
                    {(props) => (
                      <select
                        {...props}
                        value={extra.bearingTypeId}
                        onChange={(e) => updateExtra(extra.key, { bearingTypeId: e.target.value })}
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
                  <Field label="Storlek" hint={bearingHints.size} error={extraError(extra.key, 'size')}>
                    {(props) => (
                      <input
                        {...props}
                        value={extra.size}
                        onChange={(e) => updateExtra(extra.key, { size: e.target.value })}
                      />
                    )}
                  </Field>
                  <Field
                    label="Serienummer"
                    hint={bearingHints.serialNumber}
                    error={extraError(extra.key, 'serialNumber')}
                  >
                    {(props) => (
                      <input
                        {...props}
                        value={extra.serialNumber}
                        onChange={(e) => updateExtra(extra.key, { serialNumber: e.target.value })}
                      />
                    )}
                  </Field>
                </div>
                <Field label="Kommentar" error={extraError(extra.key, 'comment')}>
                  {(props) => (
                    <input
                      {...props}
                      value={extra.comment}
                      onChange={(e) => updateExtra(extra.key, { comment: e.target.value })}
                    />
                  )}
                </Field>
              </fieldset>
            ))}

            <button
              type="button"
              className="button-secondary add-bearing"
              onClick={() => setExtras((rows) => [...rows, emptyExtra()])}
            >
              <span aria-hidden="true">+</span> Lägg till lager som inte stod på ordern
            </button>
            {bearingTypes.isError && <p role="alert">Kunde inte hämta lagertyperna. Ladda om sidan.</p>}

            <div className="form-actions">
              <button type="submit" disabled={confirm.isPending}>
                {confirm.isPending ? 'Sparar…' : 'Bekräfta mottagning'}
              </button>
              <Link to="/arbetsko" className="button button-secondary">
                Avbryt
              </Link>
            </div>
          </>
        )}
      </form>

      {/* Efter mottagningen är arbetskön nästa steg (#91). */}
      {confirm.isSuccess && (
        <div className="form-actions">
          <Link to="/arbetsko" className="button">
            Till arbetskön
          </Link>
        </div>
      )}
    </main>
  )
}
