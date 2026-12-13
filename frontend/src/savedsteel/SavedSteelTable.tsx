import { useId } from 'react'
import { formatMonth } from '../orders/dateTime'
import { Loading } from '../ui/Loading'
import { formatKg } from './formatKg'
import { savedSteelTexts, useSavedSteel } from './useSavedSteel'

// US-3.3 på centrumchefens översikt: sparat stål per kund och månad. Ett fel här visas som text, så att det
// inte tar över sidan när ledtiderna går att visa.
export function SavedSteelTable() {
  const savedSteel = useSavedSteel()
  const headingId = useId()

  return (
    <section>
      <h2 id={headingId}>Sparat stål</h2>
      {savedSteel.isPending && <Loading text="Hämtar sparat stål…" />}
      {savedSteel.isError && <p>{savedSteelTexts.error}</p>}
      {savedSteel.data?.length === 0 && <p>{savedSteelTexts.empty}</p>}
      {savedSteel.data && savedSteel.data.length > 0 && (
        <div className="table-scroll">
          <table aria-labelledby={headingId}>
            <thead>
              <tr>
                <th>Kund</th>
                <th>Månad</th>
                <th className="number">Kilo</th>
              </tr>
            </thead>
            <tbody>
              {savedSteel.data.map((row) => (
                <tr key={`${row.customerName}-${row.month}`}>
                  <td>{row.customerName}</td>
                  <td>{formatMonth(row.month)}</td>
                  <td className="number">{formatKg(row.kg)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}
