import { Navigate, Route, Routes } from 'react-router'
import { AppLayout } from './auth/AppLayout'
import { AuthProvider } from './auth/AuthProvider'
import { LoginPage } from './auth/LoginPage'
import { RequireRole } from './auth/RequireRole'
import { InspectionPage } from './inspection/InspectionPage'
import { OverviewPage } from './dashboard/OverviewPage'
import { BearingPage } from './orders/BearingPage'
import { NewOrderPage } from './orders/NewOrderPage'
import { OrderPage } from './orders/OrderPage'
import { OrderListPage } from './orders/OrderListPage'
import { WorkQueuePage } from './pages/StartPages'
import { ReceivingPage } from './receiving/ReceivingPage'

export default function App() {
  return (
    <AuthProvider>
      <Routes>
        <Route path="/login" element={<LoginPage />} />

        <Route element={<AppLayout />}>
          <Route element={<RequireRole role="Kund" />}>
            <Route path="/ordrar" element={<OrderListPage />} />
            <Route path="/ordrar/ny" element={<NewOrderPage />} />
            <Route path="/ordrar/:orderId" element={<OrderPage />} />
            <Route path="/ordrar/:orderId/lager/:bearingId" element={<BearingPage />} />
          </Route>
          <Route element={<RequireRole role="Tekniker" />}>
            <Route path="/arbetsko" element={<WorkQueuePage />} />
            <Route path="/mottagning/:orderNumber" element={<ReceivingPage />} />
            <Route path="/inspektion/:bearingId" element={<InspectionPage />} />
          </Route>
          <Route element={<RequireRole role="Centrumchef" />}>
            <Route path="/oversikt" element={<OverviewPage />} />
          </Route>
        </Route>

        <Route path="*" element={<Navigate to="/login" replace />} />
      </Routes>
    </AuthProvider>
  )
}
