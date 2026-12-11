// #87: samma laddningsläge överallt. role="status" gör att skärmläsare läser upp texten.
export function Loading({ text }: { text: string }) {
  return (
    <p role="status" className="loading">
      <span className="spinner" aria-hidden="true" />
      {text}
    </p>
  )
}
