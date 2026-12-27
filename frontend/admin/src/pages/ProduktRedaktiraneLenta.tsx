import type { ReactNode } from 'react';

import { Ikona } from '../components/Ikona';
import { ProduktSekciya } from './ProduktSekciya';

interface ProduktRedaktiraneLentaProps {
  /** Бутонът „Обновяване“; без право на запис го няма. */
  update: ReactNode;
  /** Съобщенията под него. */
  notes: ReactNode;
  /** Кутията „Наличност“; при нов продукт я няма. */
  stock: ReactNode;
}

/**
 * Осемте секции вдясно, в реда от образеца на собственика (Р194), и „Наличност“ след
 * първата (И5). Работят само „Обновяване“ (Р199) и „Наличност“.
 */
export function ProduktRedaktiraneLenta({ stock, ...publikuvane }: ProduktRedaktiraneLentaProps) {
  return (
    <aside className="prod-strana__dyasno">
      <Publikuvane {...publikuvane} />
      {stock}
      <Izobrazhenie />
      <Galeriya />
      <Galeriya360 />
      <Proizvoditel />
      <Kategorii />
      <Etiketi />
      <Otzivi />
    </aside>
  );
}

const REDOVE_ZA_PUBLIKUVANE = [
  {
    label: 'Статус',
    value: 'Публична',
    path: 'M12 14.5V21M8 3.5h8l-1 5.5 3 3.5v2H6v-2L9 9z',
  },
  {
    label: 'Видимост',
    value: 'Публична',
    path:
      'M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12z'
      + 'M15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0z',
  },
  {
    label: 'Публикувано на',
    value: '—',
    path:
      'M7 3v3M17 3v3M4 9.5h16M5.5 5h13A1.5 1.5 0 0 1 20 6.5v12a1.5 1.5 0 0 1-1.5 1.5h-13'
      + 'A1.5 1.5 0 0 1 4 18.5v-12A1.5 1.5 0 0 1 5.5 5z',
  },
  {
    label: 'Видимост в каталога',
    value: 'В магазина и в търсачката',
    path: 'M4.5 4.5h6v6h-6zM13.5 4.5h6v6h-6zM4.5 13.5h6v6h-6zM13.5 13.5h6v6h-6z',
  },
];

function Publikuvane({ update, notes }: Omit<ProduktRedaktiraneLentaProps, 'stock'>) {
  return (
    <ProduktSekciya title="Публикуване" active>
      <div className="prod-strana__telo" inert>
        {REDOVE_ZA_PUBLIKUVANE.map(({ label, value, path }) => (
          <p key={label} className="prod-strana__s-ikona">
            <Ikona path={path} />
            <span>
              {label}: <strong>{value}</strong>{' '}
              <button type="button" className="prod-strana__vrazka">
                Редактиране
              </button>
            </span>
          </p>
        ))}
      </div>

      <p className="prod-strana__seo" inert>
        <Ikona path="M4 20v-7M9.5 20V9M15 20v-6M20.5 20V5" />
        SEO: — / 100
      </p>

      <div className="prod-strana__deystviya">
        <button type="button" className="prod-strana__vrazka" inert>
          Копиране като нова чернова
        </button>
        <button type="button" className="prod-strana__vrazka prod-strana__vrazka--opasno" inert>
          Преместване в кошчето
        </button>

        <div className="prod-strana__butoni">
          <button type="button" className="forma__but" inert>
            Преглед
          </button>
          {update}
        </div>

        {notes}
      </div>
    </ProduktSekciya>
  );
}

const OCHERTANIE_SNIMKA = 'M4 5.5h16v13H4zM4 16l4.5-4.5 4 4L15 13l5 4.5M15.5 9.2h.01';

function Izobrazhenie() {
  return (
    <ProduktSekciya title="Изображение за продукт">
      <div className="prod-strana__telo">
        <div className="prod-strana__snimka">
          <Ikona path={OCHERTANIE_SNIMKA} size={40} />
        </div>
        <p className="prod-strana__podskazka">
          За да редактираш или промениш изображението, натисни върху него.
        </p>
        <button type="button" className="prod-strana__vrazka prod-strana__vrazka--opasno">
          Премахване на изображението на продукта
        </button>
      </div>
    </ProduktSekciya>
  );
}

function Galeriya() {
  return (
    <ProduktSekciya title="Продуктова галерия">
      <div className="prod-strana__telo">
        <div className="prod-strana__galeriya">
          <div className="prod-strana__miniatyura">
            <Ikona path={OCHERTANIE_SNIMKA} size={24} />
          </div>
        </div>
        <button type="button" className="prod-strana__vrazka">
          Добавяне на изображения към галерията на продукта
        </button>
      </div>
    </ProduktSekciya>
  );
}

function Galeriya360() {
  return (
    <ProduktSekciya title="Галерия за 360° изглед (по избор)">
      <div className="prod-strana__telo">
        <button type="button" className="prod-strana__vrazka">
          Добавяне на снимки за 360° изглед
        </button>
      </div>
    </ProduktSekciya>
  );
}

interface Otmetka {
  name: string;
  /** Нивото в дървото; най-горното е 0. */
  level: number;
}

// Примерни. Отпадат, когато секцията се свърже: истинските марки не се четат.
const PRIMERNI_MARKI: Otmetka[] = [1, 2, 3, 4, 5, 6].map((nomer) => ({
  name: `Марка ${nomer}`,
  level: 0,
}));

/**
 * Това е марката (`brandId`), не `manufacturerName` от данните за безопасност.
 * Името идва от образеца и при свързването двете лесно се бъркат.
 */
function Proizvoditel() {
  return (
    <ProduktSekciya title="Продукти производител">
      <IzborOtSpisak
        allLabel="Всички производители"
        items={PRIMERNI_MARKI}
        addLabel="+ Добави нова търговска марка"
      />
    </ProduktSekciya>
  );
}

// Примерни. Отпадат, когато секцията се свърже: истинското дърво не се чете.
const PRIMERNI_KATEGORII: Otmetka[] = [
  { name: 'Категория 1', level: 0 },
  { name: 'Подкатегория 1.1', level: 1 },
  { name: 'Подкатегория 1.1.1', level: 2 },
  { name: 'Подкатегория 1.1.2', level: 2 },
  { name: 'Подкатегория 1.2', level: 1 },
  { name: 'Категория 2', level: 0 },
];

function Kategorii() {
  return (
    <ProduktSekciya title="Категории продукти">
      <IzborOtSpisak
        allLabel="Всички категории"
        items={PRIMERNI_KATEGORII}
        addLabel="+ Добавяне на нова категория"
      />
    </ProduktSekciya>
  );
}

/** Отстъпът на едно ниво, в пиксели. */
const OTSTAP_NA_NIVO = 18;

interface IzborOtSpisakProps {
  allLabel: string;
  items: Otmetka[];
  addLabel: string;
}

/** Общото за марките и категориите: два таба, отметки и добавяне. */
function IzborOtSpisak({ allLabel, items, addLabel }: IzborOtSpisakProps) {
  return (
    <div className="prod-strana__telo">
      <div className="prod-strana__tabove">
        <button type="button" className="prod-strana__tab prod-strana__tab--akt">
          {allLabel}
        </button>
        <button type="button" className="prod-strana__tab">
          Най-използвани
        </button>
      </div>

      <ul className="prod-strana__spisak">
        {items.map(({ name, level }) => (
          <li key={name} style={{ paddingLeft: level * OTSTAP_NA_NIVO }}>
            <label className="prod-strana__otmetka">
              <input type="checkbox" />
              {name}
            </label>
          </li>
        ))}
      </ul>

      <button type="button" className="prod-strana__vrazka">
        {addLabel}
      </button>
    </div>
  );
}

// Примерен. Отпада, когато секцията се свърже.
const PRIMERNI_ETIKETI = ['Етикет 1'];

function Etiketi() {
  return (
    <ProduktSekciya title="Етикети на продукта">
      <div className="prod-strana__telo">
        <div className="prod-strana__etiketi">
          <input className="forma__vhod" type="text" aria-label="Нов етикет" />
          <button type="button" className="forma__but">
            Нов
          </button>
        </div>
        <p className="prod-strana__podskazka">Разделяй етикетите със запетаи</p>

        {PRIMERNI_ETIKETI.map((etiket) => (
          <p key={etiket} className="prod-strana__etiket">
            <button type="button" aria-label={`Махане на „${etiket}“`}>
              ×
            </button>
            {etiket}
          </p>
        ))}

        <button type="button" className="prod-strana__vrazka">
          Избери от най-използваните етикети
        </button>
      </div>
    </ProduktSekciya>
  );
}

function Otzivi() {
  return (
    <ProduktSekciya title="Отзиви">
      <div className="prod-strana__telo">
        <button type="button" className="prod-strana__hapche">
          Добавяне на коментар
        </button>
        <p className="prod-strana__podskazka">Няма коментари.</p>
      </div>
    </ProduktSekciya>
  );
}
