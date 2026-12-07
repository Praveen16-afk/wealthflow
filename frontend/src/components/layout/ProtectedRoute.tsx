import { Navigate, useLocation } from 'react-router-dom'
import { useAuth } from '../../hooks/useAuth'
import { LoadingSpinner } from '../common/LoadingSpinner'

interface ProtectedRouteProps {
  children: React.ReactNode
  allowedRoles: string[]
}

export function homeForRole(roles: string[]) {
  if (roles.includes('Admin')) return '/admin'
  if (roles.includes('SupportAgent')) return '/support'
  return roles.includes('Customer') ? '/dashboard' : '/'
}

export function ProtectedRoute({ children, allowedRoles }: ProtectedRouteProps) {
  const { user, loading, hasRole } = useAuth()
  const location = useLocation()

  if (loading) {
    return (
      <div className="min-h-screen flex items-center justify-center">
        <LoadingSpinner size="lg" />
      </div>
    )
  }

  if (!user) {
    return <Navigate to="/login" state={{ from: location }} replace />
  }

  const hasAllowedRole = allowedRoles.some(role => hasRole(role))

  if (!hasAllowedRole) {
    return <Navigate to={homeForRole(user.roles)} replace />
  }

  return <>{children}</>
}
