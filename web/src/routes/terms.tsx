import { createFileRoute } from '@tanstack/react-router'
import { termsOfService } from '../content/legal'

export const Route = createFileRoute('/terms')({ component: TermsPage })

function TermsPage() {
  return (
    <article className="prose max-w-none whitespace-pre-wrap text-zinc-800">{termsOfService}</article>
  )
}
