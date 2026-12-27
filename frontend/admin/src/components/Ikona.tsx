interface IkonaProps {
  /** Очертанието, в поле 24×24. */
  path: string;
  size?: number;
}

/** Без запълване: `currentColor` взема цвета на текста до нея. */
export function Ikona({ path, size = 18 }: IkonaProps) {
  return (
    <svg aria-hidden="true" width={size} height={size} viewBox="0 0 24 24" fill="none"
      stroke="currentColor" strokeWidth={1.75} strokeLinecap="round" strokeLinejoin="round">
      <path d={path} />
    </svg>
  );
}
