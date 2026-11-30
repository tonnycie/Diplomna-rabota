import type { ReactNode } from 'react';

interface PoleRekviziti {
  id: string;
  'aria-invalid': true | undefined;
  'aria-describedby': string | undefined;
}

interface PoleProps {
  id: string;
  label: string;
  required?: boolean;
  hint?: string;
  error?: string;
  children: (field: PoleRekviziti) => ReactNode;
}

export function Pole({ id, label, required, hint, error, children }: PoleProps) {
  const hintId = hint ? `${id}-podskazka` : undefined;
  const errorId = error ? `${id}-greshka` : undefined;

  // Четецът трябва да прочете и подсказката, и грешката — затова и двете.
  const described = [hintId, errorId].filter(Boolean).join(' ') || undefined;

  return (
    <div className="forma__pole">
      <label className="forma__etiket" htmlFor={id}>
        {label}
        {required && <span aria-hidden="true"> *</span>}
      </label>

      {children({
        id,
        'aria-invalid': error ? true : undefined,
        'aria-describedby': described,
      })}

      {hint && (
        <p className="forma__podskazka" id={hintId}>
          {hint}
        </p>
      )}

      {error && (
        <p className="forma__greshka" id={errorId}>
          {error}
        </p>
      )}
    </div>
  );
}