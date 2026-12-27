import { OCHERTANIYA } from './EtiketVMenyuto';
import { Ikona } from './Ikona';
import './VizualenRedaktor.css';

interface ToolbarButton {
  label: string;
  path: string;
  variant?: 'akt' | 'bled' | 'shirok' | 'kray';
}

const PARVI_RED: ToolbarButton[] = [
  { label: 'Удебелен', path: 'M7 5h6a3.5 3.5 0 0 1 0 7H7zM7 12h7a3.5 3.5 0 0 1 0 7H7z' },
  { label: 'Наклонен', path: 'M10 5h8M6 19h8M14 5l-4 14' },
  {
    label: 'Списък с точки',
    path: 'M9 6h11M9 12h11M9 18h11M4.5 6h.01M4.5 12h.01M4.5 18h.01',
  },
  {
    label: 'Номериран списък',
    path:
      'M10 6h10M10 12h10M10 18h10M4 4.5l1.5-.8v4.6M3.8 11.2c.6-1.2 2.7-.9 2.7.4 0 1-2.6 1.6-2.7 2.9h2.8'
      + 'M3.8 17h2.6l-1.5 1.5c1.9-.1 2 2.2.2 2.2-.6 0-1.1-.2-1.4-.6',
  },
  {
    label: 'Цитат',
    path: 'M4.5 17.5c2.6-.8 4.5-3 4.5-6V7H4.5v5H9M14.5 17.5c2.6-.8 4.5-3 4.5-6V7h-4.5v5H19',
  },
  { label: 'Подравняване вляво', path: 'M4 6h16M4 10h10M4 14h16M4 18h10' },
  { label: 'Подравняване в средата', path: 'M4 6h16M7 10h10M4 14h16M7 18h10' },
  { label: 'Подравняване вдясно', path: 'M4 6h16M10 10h10M4 14h16M10 18h10' },
  {
    label: 'Връзка',
    path:
      'M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1'
      + 'M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1',
  },
  {
    label: 'Етикет „Прочети още“',
    path: 'M5 4v4h14V4M5 20v-4h14v4M3 12h3M9 12h2M13 12h2M18 12h3',
  },
  {
    label: 'Втори ред с бутони',
    path:
      'M3.5 5h17v14h-17zM3.5 10h17M7 7.5h.01M10.5 7.5h.01M14 7.5h.01'
      + 'M7 13h.01M10.5 13h.01M14 13h.01M17 13h.01M8 16h8',
    variant: 'akt',
  },
  { label: 'На цял екран', path: 'M9 4H4v5M15 4h5v5M9 20H4v-5M15 20h5v-5', variant: 'kray' },
];

const VTORI_RED: ToolbarButton[] = [
  {
    label: 'Зачертан',
    path:
      'M4.5 12h15M16 7.6C15.4 5.9 14 5 12 5 9.6 5 8 6.2 8 8c0 .8.3 1.5.9 2'
      + 'M8 16c.5 1.9 2 3 4.2 3 2.3 0 3.8-1.2 3.8-3 0-.6-.1-1-.4-1.4',
  },
  { label: 'Хоризонтална линия', path: 'M4 12h16' },
  { label: 'Цвят на текста', path: 'M7.5 15.5L12 4.5l4.5 11M9 12h6M5 20h14', variant: 'shirok' },
  {
    label: 'Поставяне като текст',
    path:
      'M9 4h6v3H9zM9 5.5H6.5A1.5 1.5 0 0 0 5 7v12a1.5 1.5 0 0 0 1.5 1.5h11A1.5 1.5 0 0 0 19 19V7'
      + 'a1.5 1.5 0 0 0-1.5-1.5H15M9.5 11.5h5M12 11.5V17',
  },
  {
    label: 'Изчистване на форматирането',
    path: 'M14.5 4.5l5 5-9.5 9.5H7l-3-3a1.4 1.4 0 0 1 0-2zM9 10l5.5 5.5',
  },
  { label: 'Специален знак', path: 'M5 19h4.5v-2.5a6 6 0 1 1 5 0V19H19' },
  { label: 'Намаляване на отстъпа', path: 'M4 5h16M11 10h9M11 14h9M4 19h16M7.5 9.5l-3 2.5 3 2.5' },
  { label: 'Увеличаване на отстъпа', path: 'M4 5h16M11 10h9M11 14h9M4 19h16M4.5 9.5l3 2.5-3 2.5' },
  { label: 'Отмяна', path: 'M8 5L4 9l4 4M4 9h9.5a5.5 5.5 0 0 1 0 11H9', variant: 'bled' },
  { label: 'Повторение', path: 'M16 5l4 4-4 4M20 9h-9.5a5.5 5.5 0 0 0 0 11H15', variant: 'bled' },
  {
    label: 'Клавишни комбинации',
    path:
      'M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0z'
      + 'M9.5 9.6a2.5 2.5 0 1 1 3.7 2.2c-.8.4-1.2.9-1.2 1.7M12 16.5h.01',
  },
];

const STRELKA_NADOLU = 'M7 10l5 5 5-5';

interface VizualenRedaktorProps {
  /** Името на полето за екранния четец: видимото е заглавието на секцията. */
  label: string;
  /** Полето започва от 320 px, вместо от 150. */
  tall?: boolean;
  /** Лентата под полето: броят думи и последната редакция. */
  showFooter?: boolean;
}

/**
 * Видът на редактора за описанията. Нищо в него не работи (Р194): как ще работи
 * истинският, още не е решено, затова полето е обикновена `textarea`.
 */
export function VizualenRedaktor({ label, tall = false, showFooter = false }: VizualenRedaktorProps) {
  return (
    <div className={tall ? 'viz-redaktor viz-redaktor--visok' : 'viz-redaktor'}>
      <div className="viz-redaktor__gore">
        <button type="button" className="viz-redaktor__fayl">
          <Ikona path={OCHERTANIYA.camera} size={16} />
          Добавяне на файл
        </button>

        <div className="viz-redaktor__tabove">
          <button type="button" className="viz-redaktor__tab viz-redaktor__tab--akt">
            Визуален редактор
          </button>
          <button type="button" className="viz-redaktor__tab">
            Код
          </button>
        </div>
      </div>

      <div className="viz-redaktor__ramka">
        <div className="viz-redaktor__lenta">
          <div className="viz-redaktor__red">
            <select className="viz-redaktor__stil" aria-label="Стил на текста">
              <option>Параграф</option>
            </select>
            <Butoni items={PARVI_RED} />
          </div>

          <div className="viz-redaktor__red">
            <Butoni items={VTORI_RED} />
          </div>
        </div>

        <textarea className="viz-redaktor__pole" aria-label={label} />

        {showFooter && (
          <div className="viz-redaktor__dolu">
            <span>Брой думи: 0</span>
            <span>Последна редакция от — на —</span>
          </div>
        )}
      </div>
    </div>
  );
}

function Butoni({ items }: { items: ToolbarButton[] }) {
  return items.map(({ label, path, variant }) => (
    <button
      key={label}
      type="button"
      className={variant ? `viz-redaktor__but viz-redaktor__but--${variant}` : 'viz-redaktor__but'}
      aria-label={label}
    >
      <Ikona path={path} />
      {variant === 'shirok' && <Ikona path={STRELKA_NADOLU} size={12} />}
    </button>
  ));
}
