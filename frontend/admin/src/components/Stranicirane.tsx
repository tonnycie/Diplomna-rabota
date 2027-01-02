import { PoleZaStranica } from './PoleZaStranica';
import './Stranicirane.css';

interface StraniciraneProps {
  /** Колко е намерено, вече с думата: „300 продукта“. */
  label: string;
  page: number;
  pages: number;
  onPageChange: (page: number) => void;
}

/**
 * Страниците над таблицата (Р174): стрелки и число, което се пише. До
 * седмата страница се стига наведнъж, без шест клика. Полето с „от N“ е
 * общото `PoleZaStranica`.
 */
export function Stranicirane({ label, page, pages, onPageChange }: StraniciraneProps) {
  return (
    <div className="stran">
      <span className="stran__broy">{label}</span>

      <button
        type="button"
        className="stran__strelka"
        aria-label="Предишна страница"
        disabled={page <= 1}
        onClick={() => onPageChange(page - 1)}
      >
        <svg aria-hidden="true" width="16" height="16" viewBox="0 0 24 24" fill="none"
          stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round">
          <path d="M15 6l-6 6 6 6" />
        </svg>
      </button>

      <PoleZaStranica page={page} pages={pages} onPageChange={onPageChange} />

      <button
        type="button"
        className="stran__strelka"
        aria-label="Следваща страница"
        disabled={page >= pages}
        onClick={() => onPageChange(page + 1)}
      >
        <svg aria-hidden="true" width="16" height="16" viewBox="0 0 24 24" fill="none"
          stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round">
          <path d="M9 6l6 6-6 6" />
        </svg>
      </button>
    </div>
  );
}
