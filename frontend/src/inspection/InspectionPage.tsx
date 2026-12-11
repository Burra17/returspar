import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useId, useState, type FormEvent, type ReactNode } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { ApiError, errorMessage, type FieldErrors } from '../api/client'
import { useAuth } from '../auth/auth'
import { Field } from '../forms/Field'
import { statusLabel, type BearingStatus } from '../orders/status'

const outcomes = [
  { value: 'Refurbish', label: 'Renovera' },
  { value: 'Repair', label: 'Reparera' },
  { value: 'Scrap', label: 'Skrota' },
] as const
type Outcome = (typeof outcomes)[number]['value']

const damageTypes = [
  { value: 'Cracking', label: 'Sprickbildning' },
  { value: 'Corrosion', label: 'Korrosion' },
  { value: 'Wear', label: 'Slitage' },
  { value: 'Overheating', label: 'Överhettning' },
  { value: 'Other', label: 'Annat' },
] as const
type DamageType = (typeof damageTypes)[number]['value']

const damageClasses = [1, 2, 3, 4] as const

type Inspection = {
  id: number
  serialNumber: string
  size: string
  bearingTypeName: string
  customerName: string
  orderNumber: string
  status: BearingStatus
  statusChangedAt: string
  ownerId: string | null
  ownerEmail: string | null
  currentDecision: Decision | null
}
type Decision = {
  damageClass: number
  outcome: Outcome
  damageTypes: DamageType[]
  deviationReason: string | null
  customerComment: string | null
  internalComment: string | null
}

// US-2.6: nästa steg efter beslutet, samma vägar som i API:t (Bearing.MoveTo). Steg som inte går att ångra
// kräver ett andra tryck.
type NextStep = { status: BearingStatus; label: string; confirm: boolean }
function nextStep(bearing: Inspection): NextStep | null {
  const outcome = bearing.currentDecision?.outcome
  if (bearing.status === 'Inspected' && (outcome === 'Refurbish' || outcome === 'Repair'))
    return { status: 'InProgress', label: 'Starta arbete', confirm: false }
  if (bearing.status === 'Inspected' && outcome === 'Scrap')
    return { status: 'Scrapped', label: 'Skrota', confirm: true }
  if (bearing.status === 'InProgress')
    return { status: 'ReturnedToCustomer', label: 'Skicka tillbaka', confirm: true }
  return null
}

// 10 dec 14:30. Månaden skrivs utan punkt, så som i resten av appen.
function formatChanged(iso: string) {
  const changed = new Date(iso)
  const day = changed.toLocaleDateString('sv-SE', { day: 'numeric', month: 'short' }).replace('.', '')
  const time = changed.toLocaleTimeString('sv-SE', { hour: '2-digit', minute: '2-digit' })
  return `${day} ${time}`
}
const damageTypeLabel = (type: DamageType) => damageTypes.find((t) => t.value === type)?.label ?? type

// Kundens regel (svar 5): klass 1–2 renoveras, 3 repareras och 4 skrotas. API:t har samma regel.
const suggestedOutcome = (damageClass: number): Outcome =>
  damageClass <= 2 ? 'Refurbish' : damageClass === 3 ? 'Repair' : 'Scrap'
const outcomeLabel = (outcome: Outcome) => outcomes.find((o) => o.value === outcome)!.label
const textOrNull = (text: string) => (text.trim() ? text.trim() : null)

// Varför formuläret inte visas, i samma ordning som API:t kontrollerar: ägaren först, sedan statusen.
function blockedReason(bearing: Inspection, userId: string | undefined) {
  if (bearing.ownerId === null) return 'Starta lagret från arbetskön först.'
  if (bearing.ownerId !== userId) return `Lagret ägs av ${bearing.ownerEmail}.`
  if (bearing.status !== 'Received' && !bearing.currentDecision) return 'Lagret är inte mottaget.'
  return null
}

// Samma regler som valideringen i API:t, så att teknikern ser felen direkt utan ett anrop.
function validate(decision: Omit<Decision, 'damageClass'> & { damageClass: number | null }) {
  const errors: FieldErrors = {}
  if (decision.damageClass === null) errors.damageClass = ['Välj skadeklass.']
  else if (decision.outcome !== suggestedOutcome(decision.damageClass) && !decision.deviationReason)
    errors.deviationReason = ['Skriv varför du avviker.']
  if (decision.outcome !== 'Refurbish' && decision.damageTypes.length === 0)
    errors.damageTypes = ['Välj minst en skadetyp.']
  return errors
}

// Vy 8 Inspektion (US-2.2, UC-3 steg 3–5). Stora val i stället för listor, eftersom teknikern ofta har
// handskar på sig. Skadeklassen väljer det föreslagna beslutet, och ett annat beslut kräver en motivering.
export function InspectionPage() {
  const { bearingId = '' } = useParams()
  const { authFetch, session } = useAuth()
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const [damageClass, setDamageClass] = useState<number | null>(null)
  const [outcome, setOutcome] = useState<Outcome>('Refurbish')
  const [selectedTypes, setSelectedTypes] = useState<DamageType[]>([])
  const [deviationReason, setDeviationReason] = useState('')
  const [customerComment, setCustomerComment] = useState('')
  const [internalComment, setInternalComment] = useState('')
  const [clientErrors, setClientErrors] = useState<FieldErrors>({})
  const [confirming, setConfirming] = useState<BearingStatus | null>(null)

  const inspection = useQuery({
    queryKey: ['inspection', bearingId],
    queryFn: () => authFetch<Inspection>(`/api/bearings/${encodeURIComponent(bearingId)}`),
  })

  const save = useMutation({
    mutationFn: (decision: Decision) =>
      authFetch<Inspection>(`/api/bearings/${encodeURIComponent(bearingId)}/decisions`, {
        method: 'POST',
        body: decision,
      }),
    onSuccess: async (saved) => {
      await queryClient.invalidateQueries({ queryKey: ['work-queue'] })
      navigate('/arbetsko', { state: { savedSerialNumber: saved.serialNumber } })
    },
  })

  const move = useMutation({
    mutationFn: (status: BearingStatus) =>
      authFetch<Inspection>(`/api/bearings/${encodeURIComponent(bearingId)}/status`, {
        method: 'POST',
        body: { status },
      }),
    onSuccess: async (moved) => {
      setConfirming(null)
      queryClient.setQueryData(['inspection', bearingId], moved)
      await queryClient.invalidateQueries({ queryKey: ['work-queue'] })
    },
    onError: () => setConfirming(null),
  })

  const serverErrors: FieldErrors = save.error instanceof ApiError ? save.error.errors : {}
  const errors = { ...serverErrors, ...clientErrors }
  const requestError =
    save.isError && Object.keys(serverErrors).length === 0 ? errorMessage(save.error) : null
  const suggested = damageClass === null ? null : suggestedOutcome(damageClass)
  const deviates = suggested !== null && outcome !== suggested

  function chooseClass(value: number) {
    setDamageClass(value)
    setOutcome(suggestedOutcome(value))
  }

  function toggleType(value: DamageType) {
    setSelectedTypes((current) =>
      current.includes(value) ? current.filter((t) => t !== value) : [...current, value],
    )
  }

  function handleSubmit(event: FormEvent) {
    event.preventDefault()
    const decision = {
      damageClass,
      outcome,
      // I listans ordning, oavsett i vilken ordning teknikern tryckte.
      damageTypes: damageTypes.map((t) => t.value).filter((t) => selectedTypes.includes(t)),
      deviationReason: deviates ? textOrNull(deviationReason) : null,
      customerComment: textOrNull(customerComment),
      internalComment: textOrNull(internalComment),
    }
    const found = validate(decision)
    setClientErrors(found)
    if (Object.keys(found).length === 0) save.mutate({ ...decision, damageClass: damageClass! })
  }

  if (inspection.isPending) return <main>Hämtar lagret…</main>

  if (inspection.isError) {
    const notFound = inspection.error instanceof ApiError && inspection.error.status === 404
    return (
      <main>
        <h1>Inspektion</h1>
        <p role="alert">{notFound ? 'Lagret finns inte' : errorMessage(inspection.error)}</p>
        <Link to="/arbetsko">Tillbaka till arbetskön</Link>
      </main>
    )
  }

  const bearing = inspection.data
  const blocked = blockedReason(bearing, session?.user.id)
  const header = (
    <>
      <h1>Inspektion {bearing.serialNumber}</h1>
      <p>{bearing.bearingTypeName}</p>
      <p>
        {bearing.customerName} · {bearing.orderNumber} · {bearing.size}
      </p>
      <p>
        Status: {statusLabel(bearing.status)}
        {bearing.status !== 'Received' && ` sedan ${formatChanged(bearing.statusChangedAt)}`}
      </p>
    </>
  )

  // Efter beslutet (US-2.6): beslutet och knappen för nästa steg i stället för formuläret.
  if (!blocked && bearing.currentDecision) {
    const decision = bearing.currentDecision
    const step = nextStep(bearing)
    const confirmed = step !== null && (!step.confirm || confirming === step.status)
    return (
      <main>
        {header}
        <section className="decision-summary" aria-label="Beslut">
          <p>
            Beslut: {outcomeLabel(decision.outcome)} (skadeklass {decision.damageClass})
          </p>
          {decision.damageTypes.length > 0 && (
            <p>Skadetyp: {decision.damageTypes.map(damageTypeLabel).join(', ')}</p>
          )}
          {decision.deviationReason && <p>Avviker för att: {decision.deviationReason}</p>}
          {decision.customerComment && <p>Kommentar till kunden: {decision.customerComment}</p>}
          {decision.internalComment && <p>Intern kommentar: {decision.internalComment}</p>}
        </section>

        {move.isError && <p role="alert">{errorMessage(move.error)}</p>}

        <div className="form-actions">
          {step && (
            <button
              type="button"
              className="next-step"
              disabled={move.isPending}
              onClick={() => (confirmed ? move.mutate(step.status) : setConfirming(step.status))}
            >
              {move.isPending
                ? 'Sparar…'
                : step.confirm && confirmed
                  ? `Bekräfta: ${step.label}`
                  : step.label}
            </button>
          )}
          <Link to="/arbetsko">Tillbaka till arbetskön</Link>
        </div>
      </main>
    )
  }

  // UC-3 2b: teknikern ser direkt vem som har lagret, i stället för att få veta det först när hen sparar.
  if (blocked) {
    return (
      <main>
        {header}
        <p>{blocked}</p>
        <Link to="/arbetsko">Tillbaka till arbetskön</Link>
      </main>
    )
  }

  return (
    <main>
      {header}

      {requestError && <p role="alert">{requestError}</p>}

      <form onSubmit={handleSubmit} noValidate className="order-form inspection-form">
        <Choices legend="Skadeklass" error={errors.damageClass?.[0]}>
          {damageClasses.map((value) => (
            <label key={value} className="choice">
              <input
                type="radio"
                name="damageClass"
                checked={damageClass === value}
                onChange={() => chooseClass(value)}
              />
              {value}
            </label>
          ))}
        </Choices>
        {suggested && <p className="suggestion">Förslag: {outcomeLabel(suggested)}</p>}

        <Choices legend="Beslut" error={errors.outcome?.[0]}>
          {outcomes.map((o) => (
            <label key={o.value} className="choice">
              <input
                type="radio"
                name="outcome"
                checked={damageClass !== null && outcome === o.value}
                disabled={damageClass === null}
                onChange={() => setOutcome(o.value)}
              />
              {o.label}
            </label>
          ))}
        </Choices>

        {deviates && (
          <Field label="Varför avviker du från förslaget?" error={errors.deviationReason?.[0]}>
            {(props) => (
              <textarea
                {...props}
                value={deviationReason}
                onChange={(e) => setDeviationReason(e.target.value)}
              />
            )}
          </Field>
        )}

        <Choices legend="Skadetyp" error={errors.damageTypes?.[0]}>
          {damageTypes.map((t) => (
            <label key={t.value} className="choice">
              <input
                type="checkbox"
                checked={selectedTypes.includes(t.value)}
                onChange={() => toggleType(t.value)}
              />
              {t.label}
            </label>
          ))}
        </Choices>

        <Field label="Kommentar till kunden" error={errors.customerComment?.[0]}>
          {(props) => (
            <textarea
              {...props}
              value={customerComment}
              onChange={(e) => setCustomerComment(e.target.value)}
            />
          )}
        </Field>
        <Field label="Intern kommentar" error={errors.internalComment?.[0]}>
          {(props) => (
            <textarea
              {...props}
              value={internalComment}
              onChange={(e) => setInternalComment(e.target.value)}
            />
          )}
        </Field>

        <div className="form-actions">
          <button type="submit" disabled={save.isPending}>
            {save.isPending ? 'Sparar…' : 'Spara beslut'}
          </button>
          <Link to="/arbetsko">Tillbaka till arbetskön</Link>
        </div>
      </form>
    </main>
  )
}

// En grupp med stora val. Felet hör till gruppen och läses upp med den.
function Choices({
  legend,
  error,
  children,
}: {
  legend: string
  error: string | undefined
  children: ReactNode
}) {
  const errorId = useId()
  return (
    <fieldset
      className="choices"
      aria-invalid={error ? true : undefined}
      aria-describedby={error ? errorId : undefined}
    >
      <legend>{legend}</legend>
      <div className="choice-buttons">{children}</div>
      {error && (
        <p id={errorId} className="field-error">
          {error}
        </p>
      )}
    </fieldset>
  )
}
