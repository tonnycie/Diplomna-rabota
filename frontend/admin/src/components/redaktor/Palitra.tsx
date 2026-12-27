import { useEffect, useId, useRef, useState } from 'react';
import type { ToggleEvent } from 'react';

import { Ikona } from '../Ikona';

/* Числа, а не токени: цветът се записва в текста и остава, и ако видът на
   магазина се смени. */
const TSVETOVE = [
  { hex: '#141413', name: 'Мастило' },
  { hex: '#6e675c', name: 'Сиво' },
  { hex: '#7a5f26', name: 'Тъмно злато' },
  { hex: '#6b2f38', name: 'Бордо' },
  { hex: '#2f6b4f', name: 'Зелено' },
  { hex: '#a23b32', name: 'Червено' },
];

/** Разстоянието до бутона и до края на екрана, в пиксели. */
const PROLUKA = 6;

interface PalitraProps {
  /** Цветът под курсора, `#rrggbb`. */
  color: string | null;
  disabled: boolean;
  /** `null` маха цвета. */
  onPick: (color: string | null) => void;
}

/** Бутонът „Цвят на текста“ и прозорчето под него. */
export function Palitra({ color, disabled, onPick }: PalitraProps) {
  const id = useId();
  const butonRef = useRef<HTMLButtonElement>(null);
  const palitraRef = useRef<HTMLDivElement>(null);
  const [drug, setDrug] = useState('#000000');
  const [otvorena, setOtvorena] = useState(false);

  // Браузърът затваря прозорчето с Esc сам, но не и когато курсорът е в текста: там
  // ProseMirror спира клавиша. Не стига и до целия екран: той се затваря след него.
  useEffect(() => {
    if (!otvorena) {
      return;
    }

    function zatvori(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        event.preventDefault();
        event.stopPropagation();
        palitraRef.current?.hidePopover();
      }
    }

    document.addEventListener('keydown', zatvori, true);

    return () => document.removeEventListener('keydown', zatvori, true);
  }, [otvorena]);

  /**
   * Мястото се смята тук: прозорчето е над цялата страница и не знае къде е
   * бутонът му. Преди да се покаже, още няма размер, затова не излизането от
   * екрана се оправя след това.
   */
  function postavi({ newState }: ToggleEvent<HTMLDivElement>) {
    const buton = butonRef.current?.getBoundingClientRect();
    const palitra = palitraRef.current;

    if (newState !== 'open' || !buton || !palitra) {
      return;
    }

    const { width, height } = palitra.getBoundingClientRect();
    const naydalech = (myasto: number, kray: number) =>
      `${Math.max(PROLUKA, Math.min(myasto, kray - PROLUKA))}px`;

    palitra.style.left = naydalech(buton.left, window.innerWidth - width);
    palitra.style.top = naydalech(buton.bottom + PROLUKA, window.innerHeight - height);
  }

  function izberi(novo: string | null) {
    palitraRef.current?.hidePopover();
    onPick(novo);
  }

  return (
    <>
      <button
        ref={butonRef}
        type="button"
        popoverTarget={id}
        className="viz-redaktor__but viz-redaktor__but--shirok"
        aria-label="Цвят на текста"
        title="Цвят на текста"
        disabled={disabled}
        onMouseDown={(event) => event.preventDefault()}
      >
        <span className="viz-redaktor__cvyat" style={{ borderColor: color ?? 'currentcolor' }}>
          <Ikona path="M7.5 15.5L12 4.5l4.5 11M9 12h6" />
        </span>
        <Ikona path="M7 10l5 5 5-5" size={12} />
      </button>

      <div
        ref={palitraRef}
        id={id}
        popover="auto"
        className="viz-redaktor__palitra"
        onBeforeToggle={postavi}
        onToggle={(event) => {
          postavi(event);
          setOtvorena(event.newState === 'open');
        }}
      >
        <div className="viz-redaktor__cvetove">
          {TSVETOVE.map(({ hex, name }) => (
            <button
              key={hex}
              type="button"
              title={name}
              aria-label={name}
              aria-pressed={hex === color}
              style={{ background: hex }}
              onClick={() => izberi(hex)}
            />
          ))}
        </div>

        {/* С „Приложи“, а не при избора: докато се влачи, полето праща десетки
            стойности и всяка би била отделна стъпка за „Отмяна“. */}
        <div className="viz-redaktor__drug">
          <label>
            Друг цвят{' '}
            <input type="color" value={drug} onChange={(event) => setDrug(event.target.value)} />
          </label>
          <button
            type="button"
            className="prod-strana__hapche prod-strana__hapche--malko"
            onClick={() => izberi(drug)}
          >
            Приложи
          </button>
        </div>

        <button type="button" className="prod-strana__vrazka" onClick={() => izberi(null)}>
          Без цвят
        </button>
      </div>
    </>
  );
}
