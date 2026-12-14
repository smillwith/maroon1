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
      { title: 'maroon1' },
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
      <body className="min-h-screen bg-zinc-50 text-zinc-900">
        <header className="border-b border-zinc-200 bg-white">
          <nav className="mx-auto flex max-w-3xl items-center justify-between gap-4 px-4 py-3 text-sm">
            <Link to="/" className="font-semibold text-zinc-900">
              maroon1
            </Link>
            <div className="flex flex-wrap items-center gap-4">
              <Link to="/terms" className="text-zinc-600 hover:text-zinc-900">
                Terms
              </Link>
              <Link to="/privacy" className="text-zinc-600 hover:text-zinc-900">
                Privacy
              </Link>
              {session ? (
                <button type="button" className="text-zinc-600 hover:text-zinc-900" onClick={signOut}>
                  Sign out
                </button>
              ) : (
                <>
                  <Link to="/login" className="text-zinc-600 hover:text-zinc-900">
                    Log in
                  </Link>
                  <Link
                    to="/register"
                    className="rounded-md bg-zinc-900 px-3 py-1.5 font-medium text-white hover:bg-zinc-700"
                  >
                    Register
                  </Link>
                </>
              )}
            </div>
          </nav>
        </header>
        <main className="mx-auto max-w-3xl px-4 py-10">
          <Outlet />
        </main>
        <Scripts />
      </body>
    </html>
  )
}
