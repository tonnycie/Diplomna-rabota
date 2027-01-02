import './ProfilnaSnimka.css';

interface ProfilnaSnimkaProps {
  /** Адресът на снимката или null — тогава се рисува вграденото „човече“. */
  url: string | null;
  /** Името на човека, за алт текста на снимката. */
  ime: string;
  /** Диаметърът в пиксели; таблицата ползва 28, детайлът — по-голям. */
  razmer?: number;
}

/**
 * Кръгчето със снимката на профила (решение 15). Без снимка се показва
 * неутрално SVG „човече“, както в WooCommerce — вградено, не файл: няма
 * какво да се чупи при празна библиотека.
 */
export function ProfilnaSnimka({ url, ime, razmer = 28 }: ProfilnaSnimkaProps) {
  if (url) {
    return (
      <img
        className="prof-snimka"
        src={url}
        alt={`Снимка на ${ime}`}
        width={razmer}
        height={razmer}
        loading="lazy"
      />
    );
  }

  return (
    <svg
      className="prof-snimka prof-snimka--prazna"
      width={razmer}
      height={razmer}
      viewBox="0 0 32 32"
      role="img"
      aria-label={`${ime} — без снимка`}
    >
      <circle cx="16" cy="16" r="16" fill="var(--line, #e3ded4)" />
      <circle cx="16" cy="12.5" r="5.5" fill="var(--ink2, #8a8377)" />
      <path
        d="M4.5 29.5a11.5 9.5 0 0 1 23 0"
        fill="var(--ink2, #8a8377)"
      />
    </svg>
  );
}
