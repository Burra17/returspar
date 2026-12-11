import { formatMonth } from '../orders/dateTime'
import { formatKg } from './formatKg'
import { savedSteelTexts, useSavedSteel } from './useSavedSteel'

// US-3.3 för kunden: senaste månaden med besparing och summan för tolv månader. Svaret har bara kundens
// eget företag, så alla rader kan summeras.
export function SavedSteelSummary() {
  const savedSteel = useSavedSteel()

  if (savedSteel.isPending) {
    return null
  }

  if (savedSteel.isError) {
    return <p>{savedSteelTexts.error}</p>
  }

  const [latest] = savedSteel.data
  if (!latest) {
    return <p className="info-box surface">{savedSteelTexts.empty}</p>
  }

  const total = savedSteel.data.reduce((sum, row) => sum + row.kg, 0)
  return (
    <p className="info-box surface">
      Sparat stål: {formatKg(latest.kg)} i {formatMonth(latest.month, 'long')} · {formatKg(total)} senaste 12
      månaderna
    </p>
  )
}
