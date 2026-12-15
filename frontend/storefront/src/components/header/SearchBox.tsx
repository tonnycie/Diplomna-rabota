import { useEffect, useRef, useState } from 'react';

import { evro, leva } from '@shared/pari';

import { flatten, SEARCH_MIN_LENGTH, useSuggest } from '../../api/search';
import { IconClose, IconSearch } from '../icons';
import { SearchThumb } from './SearchThumb';
import './SearchBox.css';

/* Забавяне 280 ms, както в макета: панелът не се прежълтява при всеки
   натиснат клавиш, а заявките не тръгват по една на знак. */
const DEBOUNCE = 280;

const FULL_PLACEHOLDER = 'Търси модел, серия, марка или перо…';
const SHORT_PLACEHOLDER = 'Търси в магазина…';

interface SearchBoxProps {
  /** Под 860px формата е панел, който се отваря с иконата. */
  open: boolean;
  onClose: () => void;
}

export function SearchBox({ open, onClose }: SearchBoxProps) {
  const [value, setValue] = useState('');
  const [debounced, setDebounced] = useState('');
  const [panelOpen, setPanelOpen] = useState(false);
  const [narrow, setNarrow] = useState(false);

  const formRef = useRef<HTMLFormElement>(null);
  const inputRef = useRef<HTMLInputElement>(null);

  const isLongEnough = value.trim().length >= SEARCH_MIN_LENGTH;

  useEffect(() => {
    const timer = window.setTimeout(() => setDebounced(value), DEBOUNCE);
    return () => window.clearTimeout(timer);
  }, [value]);

  const { data, isFetching } = useSuggest(debounced);
  const loading = isLongEnough && (isFetching || debounced.trim() !== value.trim());

  // Трите групи в един списък: продуктите първи, после категориите и
  // марките. Етикетът под името казва кое е кое.
  const items = flatten(data);

  // Дългият текст се реже на тесен екран, затова там е по-кратък.
  useEffect(() => {
    const query = window.matchMedia('(max-width: 560px)');
    setNarrow(query.matches);

    function sync(event: MediaQueryListEvent) {
      setNarrow(event.matches);
    }

    query.addEventListener('change', sync);
    return () => query.removeEventListener('change', sync);
  }, []);

  // Клик извън формата и Escape затварят панела.
  useEffect(() => {
    function onDocumentClick(event: MouseEvent) {
      if (formRef.current && !formRef.current.contains(event.target as Node)) {
        setPanelOpen(false);
      }
    }

    function onKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        setPanelOpen(false);
      }
    }

    document.addEventListener('click', onDocumentClick);
    document.addEventListener('keydown', onKeyDown);

    return () => {
      document.removeEventListener('click', onDocumentClick);
      document.removeEventListener('keydown', onKeyDown);
    };
  }, []);

  useEffect(() => {
    if (open) {
      inputRef.current?.focus();
    }
  }, [open]);

  const showPanel = panelOpen && isLongEnough;

  return (
    <form
      className={loading ? 'search loading' : 'search'}
      role="search"
      action="/tarsene"
      ref={formRef}
      onSubmit={(event) => event.preventDefault()}
    >
      <IconSearch />

      <label htmlFor="q" className="sr">
        Търсене в магазина
      </label>

      <input
        id="q"
        name="q"
        type="search"
        ref={inputRef}
        value={value}
        placeholder={narrow ? SHORT_PLACEHOLDER : FULL_PLACEHOLDER}
        autoComplete="off"
        aria-controls="sdrop"
        aria-expanded={showPanel}
        onChange={(event) => {
          setValue(event.target.value);
          setPanelOpen(event.target.value.trim().length >= SEARCH_MIN_LENGTH);
        }}
        onFocus={() => {
          if (isLongEnough) {
            setPanelOpen(true);
          }
        }}
      />

      <span className="sspin" aria-hidden="true" />

      <button type="submit" className="searchbtn">
        Търси
      </button>

      <button type="button" className="sclose tap" aria-label="Затвори търсенето" onClick={onClose}>
        <IconClose />
      </button>

      <div
        className="sdrop"
        id="sdrop"
        role="region"
        aria-label="Резултати от търсенето"
        aria-live="polite"
        hidden={!showPanel}
      >
        {data && items.length === 0 && (
          <p className="sempty">
            Нищо не е намерено за „{debounced.trim()}“. Опитайте с име на модел, серия или вид.
          </p>
        )}

        {data && items.length > 0 && (
          <>
            <ul>
              {items.map((item) => (
                <li key={item.url}>
                  <a className="sitem" href={item.url}>
                    <span className="sthumb" aria-hidden="true">
                      {/* Истинската снимка, щом я има; иконата от макета е
                          резервният вариант за запис без снимка. */}
                      {item.imageMediaAssetId ? (
                        <img
                          src={`/media/${item.imageMediaAssetId}/thumb`}
                          alt=""
                          loading="lazy"
                          width={44}
                          height={44}
                        />
                      ) : (
                        <SearchThumb icon={item.kind} />
                      )}
                    </span>
                    <span className="sname">
                      {item.name}
                      <small>{item.label}</small>
                    </span>
                    {item.price !== null && (
                      <span className="sprice">
                        {evro(item.price)}
                        <small>{leva(item.priceBgn)}</small>
                      </span>
                    )}
                  </a>
                </li>
              ))}
            </ul>

            <a className="sall" href={`/tarsene?q=${encodeURIComponent(debounced.trim())}`}>
              Виж всички резултати
            </a>
          </>
        )}
      </div>
    </form>
  );
}