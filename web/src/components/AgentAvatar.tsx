import { useState } from 'react'

const placeholderSrc = '/agent-placeholder.svg'

type AgentAvatarProps = {
  src?: string | null
  alt: string
  size?: 'sm' | 'md' | 'lg'
  className?: string
}

const sizeClasses = {
  sm: 'h-8 w-8 rounded-lg',
  md: 'h-10 w-10 rounded-lg',
  lg: 'h-14 w-14 rounded-lg',
} as const

export function AgentAvatar({ src, alt, size = 'md', className = '' }: AgentAvatarProps) {
  const [failed, setFailed] = useState(false)
  const resolved = failed || !src ? placeholderSrc : src

  return (
    <img
      src={resolved}
      alt={alt}
      width={size === 'lg' ? 56 : size === 'md' ? 40 : 32}
      height={size === 'lg' ? 56 : size === 'md' ? 40 : 32}
      className={`shrink-0 object-cover ${sizeClasses[size]} ${className}`}
      onError={() => setFailed(true)}
    />
  )
}