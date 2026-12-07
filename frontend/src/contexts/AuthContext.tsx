import { createContext, useContext, useState, useEffect, ReactNode } from 'react'
import { authApi } from '../api/authApi'
import type { SignInRole } from '../api/authApi'

interface User {
  userId: string
  email: string
  roles: string[]
  createdAt?: string
  lastLoginAt?: string | null
}

interface AuthContextType {
  user: User | null
  accessToken: string | null
  refreshToken: string | null
  loading: boolean
  login: (email: string, password: string, role: SignInRole) => Promise<void>
  register: (email: string, password: string, confirmPassword: string) => Promise<void>
  logout: () => Promise<void>
  refreshUser: () => Promise<void>
  hasRole: (role: string) => boolean
}

const AuthContext = createContext<AuthContextType | undefined>(undefined)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null)
  const [accessToken, setAccessToken] = useState<string | null>(null)
  const [refreshToken, setRefreshToken] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  const loadStoredAuth = () => {
    const storedAccessToken = localStorage.getItem('accessToken')
    const storedRefreshToken = localStorage.getItem('refreshToken')
    const storedUser = localStorage.getItem('user')

    if (storedAccessToken && storedRefreshToken && storedUser) {
      setAccessToken(storedAccessToken)
      setRefreshToken(storedRefreshToken)
      try {
        setUser(JSON.parse(storedUser))
      } catch {
        localStorage.removeItem('user')
        localStorage.removeItem('accessToken')
        localStorage.removeItem('refreshToken')
        setAccessToken(null)
        setRefreshToken(null)
      }
    }
    setLoading(false)
  }

  const login = async (email: string, password: string, role: SignInRole) => {
    const response = await authApi.login({ email, password, role })
    if (response.success && response.data) {
      const { accessToken, refreshToken, ...userData } = response.data
      localStorage.setItem('accessToken', accessToken)
      localStorage.setItem('refreshToken', refreshToken)
      localStorage.setItem('user', JSON.stringify(userData))
      setAccessToken(accessToken)
      setRefreshToken(refreshToken)
      setUser(userData)
    } else {
      throw new Error(response.message || 'Login failed')
    }
  }

  const register = async (email: string, password: string, confirmPassword: string) => {
    const response = await authApi.register({ email, password, confirmPassword })
    if (response.success && response.data) {
      const { accessToken, refreshToken, ...userData } = response.data
      localStorage.setItem('accessToken', accessToken)
      localStorage.setItem('refreshToken', refreshToken)
      localStorage.setItem('user', JSON.stringify(userData))
      setAccessToken(accessToken)
      setRefreshToken(refreshToken)
      setUser(userData)
    } else {
      throw new Error(response.message || 'Registration failed')
    }
  }

  const logout = async () => {
    try {
      await authApi.revokeToken({ refreshToken: localStorage.getItem('refreshToken') ?? undefined })
    } catch {
      // Ignore errors on logout
    } finally {
      localStorage.removeItem('accessToken')
      localStorage.removeItem('refreshToken')
      localStorage.removeItem('user')
      setAccessToken(null)
      setRefreshToken(null)
      setUser(null)
    }
  }

  const refreshUser = async () => {
    if (!accessToken) return
    try {
      const response = await authApi.getCurrentUser()
      if (response.success && response.data) {
        localStorage.setItem('user', JSON.stringify(response.data))
        setUser(response.data)
      }
    } catch {
      // Ignore errors
    }
  }

  const hasRole = (role: string) => {
    return user?.roles.includes(role) ?? false
  }

  useEffect(() => {
    loadStoredAuth()
  }, [])

  return (
    <AuthContext.Provider value={{ user, accessToken, refreshToken, loading, login, register, logout, refreshUser, hasRole }}>
      {children}
    </AuthContext.Provider>
  )
}

export function useAuth() {
  const context = useContext(AuthContext)
  if (context === undefined) {
    throw new Error('useAuth must be used within an AuthProvider')
  }
  return context
}
