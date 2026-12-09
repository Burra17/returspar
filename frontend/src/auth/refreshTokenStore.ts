// Refresh token sparas i sessionStorage (docs/06, US-4.2). Den överlever en omladdning men försvinner
// när fliken stängs, så en delad surfplatta lämnar ingen inloggning kvar. Access token ligger bara i minnet.
const KEY = 'returspar.refreshToken'

export const refreshTokenStore = {
  get: () => sessionStorage.getItem(KEY),
  set: (token: string) => sessionStorage.setItem(KEY, token),
  clear: () => sessionStorage.removeItem(KEY),
}
