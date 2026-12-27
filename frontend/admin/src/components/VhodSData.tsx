import type { FocusEvent, Ref } from 'react';

/** Непълната дата стига до формата като празна: само самото поле знае, че в него има нещо. */
export const NEPALNA_DATA = 'Датата не е пълна.';

export interface VhodSDataProps {
  id: string;
  /** Името на полето във формата: по него се намира непълната дата. */
  name: string;
  value: string;
  error: string | undefined;
  editable: boolean;
  ref?: Ref<HTMLInputElement>;
  onChange: (data: string) => void;
  /** При излизане: останала ли е датата непълна. */
  onLeave: (nepalna: boolean) => void;
}

/** Поле за дата с отказа под него. Етикетът е на повикващия. */
export function VhodSData({
  id,
  name,
  value,
  error,
  editable,
  ref,
  onChange,
  onLeave,
}: VhodSDataProps) {
  return (
    <>
      <input
        ref={ref}
        id={id}
        name={name}
        className="forma__vhod"
        type="date"
        min="2020-01-01"
        // Без таван Chrome приема година с пет цифри, а такава дата сървърът не може
        // да прочете.
        max="2100-12-31"
        readOnly={!editable}
        value={value}
        aria-invalid={error ? true : undefined}
        aria-describedby={error ? `${id}-greshka` : undefined}
        onChange={(event) => onChange(event.target.value)}
        onBlur={(event: FocusEvent<HTMLInputElement>) =>
          onLeave(event.target.validity.badInput)
        }
      />
      {error && (
        <p className="forma__greshka" id={`${id}-greshka`}>
          {error}
        </p>
      )}
    </>
  );
}
