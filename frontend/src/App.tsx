import { Navigate, Route, Routes } from 'react-router-dom'
import { AppLayout } from './components/layout/AppLayout'
import { ProtectedRoute } from './components/layout/ProtectedRoute'
import { VerifyEmailPage } from './pages/VerifyEmailPage'
import { Landing, SignIn } from './pages/PublicPages'
import { Dashboard, Profile, Products } from './pages/CustomerPages'
import { ApplicationList, NewApplication, ApplicationDetail } from './pages/ApplicationPages'
import { CustomerList } from './pages/CustomerPages'
import { TicketList, TicketDetail } from './pages/TicketPages'

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<Landing />} />
      <Route path="/login" element={<SignIn key="login" />} />
      <Route path="/register" element={<SignIn key="register" register />} />
      <Route path="/verify-email" element={<VerifyEmailPage />} />

      <Route element={<ProtectedRoute allowedRoles={['Customer']}><AppLayout /></ProtectedRoute>}>
        <Route path="/dashboard" element={<Dashboard />} />
        <Route path="/profile" element={<Profile />} />
        <Route path="/products" element={<Products />} />
        <Route path="/applications/new" element={<NewApplication />} />
        <Route path="/applications" element={<ApplicationList />} />
        <Route path="/applications/:id" element={<ApplicationDetail />} />
        <Route path="/tickets" element={<TicketList />} />
        <Route path="/tickets/:id" element={<TicketDetail />} />
      </Route>

      <Route element={<ProtectedRoute allowedRoles={['Admin']}><AppLayout /></ProtectedRoute>}>
        <Route path="/admin" element={<Navigate to="/admin/applications" replace />} />
        <Route path="/admin/applications" element={<ApplicationList admin />} />
        <Route path="/admin/applications/:id" element={<ApplicationDetail admin />} />
        <Route path="/admin/customers" element={<CustomerList />} />
      </Route>

      <Route element={<ProtectedRoute allowedRoles={['SupportAgent', 'Admin']}><AppLayout /></ProtectedRoute>}>
        <Route path="/support" element={<TicketList staff />} />
        <Route path="/support/tickets/:id" element={<TicketDetail staff />} />
      </Route>

      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}
