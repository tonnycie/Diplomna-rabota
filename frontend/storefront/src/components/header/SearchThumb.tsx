/* Миниатюри за редовете в панела на търсенето, пренесени от макета.

   От Етап 7 истинската снимка е първият избор — иконата остава за записите
   без снимка. Затова ключовете са и видовете от отговора (`product`,
   `category`, `brand`): подсказка за категория няма продуктова снимка и няма
   да я има, значи за нея иконата не е резервен вариант, а истинският. */

const paths: Record<string, React.ReactNode> = {
  pen: (
    <g transform="rotate(45 60 60)">
      <rect x="52" y="10" width="16" height="66" rx="8" />
      <path d="M52 80 L60 106 L68 80 Z" />
      <line x1="60" y1="88" x2="60" y2="97" />
      <line x1="52" y1="24" x2="68" y2="24" />
    </g>
  ),
  ink: (
    <>
      <path d="M48 18h24v14l12 16v46a8 8 0 0 1-8 8H44a8 8 0 0 1-8-8V48l12-16z" />
      <line x1="36" y1="66" x2="84" y2="66" />
    </>
  ),
  cart: (
    <>
      <rect x="26" y="40" width="28" height="48" rx="6" />
      <rect x="66" y="40" width="28" height="48" rx="6" />
      <line x1="40" y1="28" x2="40" y2="40" />
      <line x1="80" y1="28" x2="80" y2="40" />
    </>
  ),
  case: (
    <>
      <rect x="38" y="16" width="44" height="88" rx="10" />
      <path d="M38 40h44" />
      <circle cx="60" cy="52" r="3.5" />
    </>
  ),
  set: (
    <>
      <rect x="22" y="38" width="76" height="52" rx="8" />
      <path d="M22 56h76" />
      <path d="M50 38v-8h20v8" />
    </>
  ),
};

/** Видът от отговора → икона от макета. */
const poVid: Record<string, string> = {
  product: 'pen',
  category: 'set',
  brand: 'case',
};

export function SearchThumb({ icon }: { icon: string }) {
  const klyuch = poVid[icon] ?? icon;

  return (
    <svg
      viewBox="0 0 120 120"
      fill="none"
      stroke="currentColor"
      strokeWidth={4}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {paths[klyuch] ?? paths.pen}
    </svg>
  );
}