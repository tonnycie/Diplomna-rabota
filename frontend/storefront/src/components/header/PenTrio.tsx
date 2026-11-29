type PenKind = 'f' | 'b';

/* Трио писалки за картите на „Колекции“: три една до друга с леки
   индивидуални наклони, както са снимани в макета. Четири комбинации
   писалка/химикалка дават четири различни троа. */

function pen(cx: number, kind: PenKind, top: number) {
  const left = cx - 8;
  const right = cx + 8;

  if (kind === 'f') {
    return (
      <>
        <rect x={left} y={top} width={16} height={98 - top} rx={8} />
        <path d={`M${left} 102 L${cx} 128 L${right} 102 Z`} />
        <line x1={cx} y1={109} x2={cx} y2={119} />
        <line x1={left} y1={top + 16} x2={right} y2={top + 16} />
      </>
    );
  }

  return (
    <>
      <rect x={left} y={top - 4} width={16} height={102 - top} rx={8} />
      <path d={`M${left + 2} 102 L${cx} 124 L${right - 2} 102`} />
      <rect x={cx - 5} y={top - 14} width={10} height={11} rx={4} />
      <line x1={left} y1={top + 12} x2={right} y2={top + 12} />
      <line x1={right} y1={top + 4} x2={right + 3} y2={top + 26} />
    </>
  );
}

const COMBOS: PenKind[][] = [
  ['f', 'b', 'f'],
  ['b', 'f', 'b'],
  ['f', 'f', 'b'],
  ['b', 'f', 'f'],
];

export function PenTrio({ index }: { index: number }) {
  const combo = COMBOS[index % COMBOS.length] ?? COMBOS[0]!;
  const [a, b, c] = [combo[0]!, combo[1]!, combo[2]!];

  return (
    <svg
      viewBox="0 0 220 150"
      fill="none"
      stroke="currentColor"
      strokeWidth={2.2}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      <g transform="rotate(-12 60 80)">{pen(60, a, 26)}</g>
      <g>{pen(110, b, 14)}</g>
      <g transform="rotate(12 160 80)">{pen(160, c, 26)}</g>
    </svg>
  );
}