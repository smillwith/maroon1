import { HeadContent, Link, Outlet, Scripts, createRootRoute } from '@tanstack/react-router'
import { QueryClientProvider } from '@tanstack/react-query'
import appCss from '../styles.css?url'
import { AuthProvider, useAuth } from '../lib/auth-context'
import { queryClient } from '../lib/query-client'
import '../lib/api-client'

export const Route = createRootRoute({
  head: () => ({
    meta: [
      { charSet: 'utf-8' },
      { name: 'viewport', content: 'width=device-width, initial-scale=1' },
      { title: 'Maroon 1 - Chat App' },
    ],
    links: [{ rel: 'stylesheet', href: appCss }],
  }),
  component: RootComponent,
})

function RootComponent() {
  return (
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <RootDocument />
      </AuthProvider>
    </QueryClientProvider>
  )
}

function RootDocument() {
  const { session, signOut } = useAuth()

  return (
    <html lang="en">
      <head>
        <HeadContent />
      </head>
      <body className="flex min-h-screen flex-col bg-maroon-surface text-zinc-900">
        <header className="shrink-0 border-b border-maroon-dark/40 bg-maroon text-white">
          <nav className="mx-auto flex max-w-3xl items-center justify-between gap-4 px-4 py-3 text-sm">
            <Link to="/" className="font-semibold text-white">
              Maroon 1
            </Link>
            <div className="flex flex-wrap items-center gap-4">
              <Link to="/terms" className="text-white/85 hover:text-white">
                Terms
              </Link>
              <Link to="/privacy" className="text-white/85 hover:text-white">
                Privacy
              </Link>
              {session ? (
                <button type="button" className="text-white/85 hover:text-white" onClick={signOut}>
                  Sign out
                </button>
              ) : (
                <>
                  <Link to="/login" className="text-white/85 hover:text-white">
                    Log in
                  </Link>
                  <Link
                    to="/register"
                    className="rounded-md bg-white px-3 py-1.5 font-medium text-maroon hover:bg-white/90"
                  >
                    Register
                  </Link>
                </>
              )}
            </div>
          </nav>
        </header>
        <main className="mx-auto flex min-h-0 w-full max-w-3xl flex-1 flex-col px-4 py-6">
          <Outlet />
        </main>
        <Scripts />
      </body>
    </html>
  )
}
