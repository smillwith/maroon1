import { createFileRoute } from '@tanstack/react-router'
import { privacyPolicy } from '../content/legal'

export const Route = createFileRoute('/privacy')({ component: PrivacyPage })

function PrivacyPage() {
  return (
    <article className="prose max-w-none whitespace-pre-wrap text-zinc-800">{privacyPolicy}</article>
  )
}
