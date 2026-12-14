import type { ComponentProps } from 'react'

type ButtonVariant = 'default' | 'outline' | 'ghost' | 'link'

const variantStyles: Record<ButtonVariant, string> = {
  default: 'bg-maroon text-white hover:bg-maroon-dark',
  outline: 'border border-zinc-300 bg-white text-zinc-900 hover:bg-zinc-50',
  ghost: 'text-zinc-900 hover:bg-white/70',
  link: 'text-maroon underline-offset-4 hover:underline',
}

export type ButtonProps = ComponentProps<'button'> & {
  variant?: ButtonVariant
}

export function Button({ variant = 'default', className, type = 'button', ...props }: ButtonProps) {
  return (
    <button
      type={type}
      className={[
        'inline-flex items-center justify-center rounded-md px-4 py-2 text-sm font-medium transition-colors disabled:opacity-60',
        variantStyles[variant],
        className,
      ]
        .filter(Boolean)
        .join(' ')}
      {...props}
    />
  )
}