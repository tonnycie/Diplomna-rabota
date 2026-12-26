import type { Ref } from 'react';

interface ProduktiMenyuProps {
  /** Надписът е и името за екранния четец, и опцията „без избор“. */
  label: string;
  /** Друг текст на първата опция, когато списъкът го няма. */
  emptyLabel?: string;
  value: string;
  onChange: (value: string) => void;
  options: { value: string; label: string }[];
  /** Взима повече от свободното място: опциите му са по-дълги от надписа. */
  wide?: boolean;
  ref?: Ref<HTMLSelectElement>;
}

/**
 * Едно падащо меню от реда над таблицата с продукти (Р174).
 *
 * Широко е колкото надписа си, не колкото най-дългата опция: `<select>` сам
 * прави второто и една дълга категория би изтикала останалите от реда.
 * Надписът се дава и на обвивката, а тя го ползва само за мярка.
 */
export function ProduktiMenyu({
  label,
  emptyLabel = label,
  value,
  onChange,
  options,
  wide = false,
  ref,
}: ProduktiMenyuProps) {
  return (
    <span
      className={wide ? 'prod-menyu prod-menyu--shiroko' : 'prod-menyu'}
      data-nadpis={emptyLabel}
    >
      <select
        ref={ref}
        className="tabl__tarsene prod-menyu__pole"
        aria-label={label}
        // Избраното може да е по-дълго от менюто и да се вижда с многоточие.
        title={options.find((opciya) => opciya.value === value)?.label}
        value={value}
        onChange={(event) => onChange(event.target.value)}
      >
        <option value="">{emptyLabel}</option>
        {options.map((opciya) => (
          <option key={opciya.value} value={opciya.value}>
            {opciya.label}
          </option>
        ))}
      </select>
    </span>
  );
}
