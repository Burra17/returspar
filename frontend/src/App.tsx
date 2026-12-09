import { Navigate, Route, Routes } from 'react-router'
import { AuthProvider } from './auth/AuthProvider'
import { LoginPage } from './auth/LoginPage'
import { RequireRole } from './auth/RequireRole'
import { OrderListPage, OverviewPage, WorkQueuePage } from './pages/StartPages'

export default function App() {
  return (
    <AuthProvider>
      <Routes>
        <Route path="/login" element={<LoginPage />} />

        <Route element={<RequireRole role="Kund" />}>
          <Route path="/ordrar" element={<OrderListPage />} />
        </Route>
        <Route element={<RequireRole role="Tekniker" />}>
          <Route path="/arbetsko" element={<WorkQueuePage />} />
        </Route>
        <Route element={<RequireRole role="Centrumchef" />}>
          <Route path="/oversikt" element={<OverviewPage />} />
        </Route>

        <Route path="*" element={<Navigate to="/login" replace />} />
      </Routes>
    </AuthProvider>
  )
}
