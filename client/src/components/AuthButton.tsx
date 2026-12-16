import { useAuth0 } from '@auth0/auth0-react'

/**
 * Renders Auth0 login/logout controls and the authenticated user's profile summary.
 */
export function AuthButton() {
  const { loginWithRedirect, logout, isAuthenticated, user, isLoading, error } = useAuth0()

  if (isLoading) {
    return <p>Loading authentication...</p>
  }

  if (error) {
    return <p role="alert">Authentication error: {error.message}</p>
  }

  if (isAuthenticated) {
    return (
      <div>
        <p>Signed in as {user?.name ?? user?.email ?? 'Authenticated user'}</p>
        <button
          type="button"
          className="counter"
          onClick={() => logout({ logoutParams: { returnTo: window.location.origin } })}
        >
          Log out
        </button>
      </div>
    )
  }

  return (
    <button type="button" className="counter" onClick={() => loginWithRedirect()}>
      Log in
    </button>
  )
}
