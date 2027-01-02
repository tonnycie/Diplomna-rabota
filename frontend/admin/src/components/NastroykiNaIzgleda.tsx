import { useId, useState } from 'react';

import { NAY_MALKO_REDOVE, NAY_MNOGO_REDOVE, razchetiBroy } from '../izgledNaTablica';
import type { TableView } from '../izgledNaTablica';
import { Pole } from './Pole';

// `Pole` рисува `forma__*` от листа на шаблона `FormPage`, а екранът с
// таблица не го внася.
import './templates/FormPage.css';
import './NastroykiNaIzgleda.css';

const GRESHEN_BROY = `Въведи цяло число от ${NAY_MALKO_REDOVE} до ${NAY_MNOGO_REDOVE}.`;

interface NastroykiNaIzgledaProps {
  /** Колоните с отметка, в реда на таблицата. */
  columns: readonly { key: string; header: string }[];
  view: TableView;
  /** Кое се брои, знае екранът: „Брой продукти на страница“. */
  pageSizeLabel: string;
  onColumnToggle: (key: string, visible: boolean) => void;
  /** Вика се само с проверено и различно число. */
  onPageSizeChange: (pageSize: number) => void;
}

/**
 * Редът със зъбното колело над таблица (Р172). Отметката важи веднага, а
 * броят чака бутона: всяка цифра иначе е заявка, и „150“ минава през 1 и 15.
 */
export function NastroykiNaIzgleda({
  columns,
  view,
  pageSizeLabel,
  onColumnToggle,
  onPageSizeChange,
}: NastroykiNaIzgledaProps) {
  const id = useId();
  const idNaPanela = `${id}-panel`;

  const [otvoreni, setOtvoreni] = useState(false);

  // Всяко отваряне и затваряне рисува съдържанието наново: неприложено число
  // не чака следващото отваряне, защото полето тогава би показвало брой,
  // който таблицата не ползва.
  const [otvaryaniya, setOtvaryaniya] = useState(0);

  function otvoriIliZatvori() {
    setOtvaryaniya((predi) => predi + 1);
    setOtvoreni((predi) => !predi);
  }

  return (
    <div className="izgled">
      <div className="izgled__red">
        <button
          type="button"
          className="izgled__zabno"
          aria-label="Настройки на изгледа"
          aria-expanded={otvoreni}
          aria-controls={idNaPanela}
          onClick={otvoriIliZatvori}
        >
          <svg aria-hidden="true" width="20" height="20" viewBox="0 0 24 24" fill="none"
            stroke="currentColor" strokeWidth={1.8} strokeLinecap="round" strokeLinejoin="round">
            <circle cx="12" cy="12" r="3" />
            <path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z" />
          </svg>
        </button>
      </div>

      <div className="izgled__panel" id={idNaPanela} hidden={!otvoreni}>
        <SadarzhanieNaIzgleda
          key={otvaryaniya}
          columns={columns}
          view={view}
          pageSizeLabel={pageSizeLabel}
          onColumnToggle={onColumnToggle}
          onPageSizeChange={onPageSizeChange}
        />
      </div>
    </div>
  );
}

/**
 * Съдържанието на панела — колоните и броят на страница. Общо за зъбното
 * колело над таблица и за менюто с трите точки в „Анализи“ (задача „Анализи“).
 */
export function SadarzhanieNaIzgleda({
  columns,
  view,
  pageSizeLabel,
  onColumnToggle,
  onPageSizeChange,
}: NastroykiNaIzgledaProps) {
  const id = useId();

  const [broy, setBroy] = useState(String(view.pageSize));
  const [greshka, setGreshka] = useState<string>();

  function prilozhi() {
    const chislo = razchetiBroy(broy);

    if (chislo === null) {
      setGreshka(GRESHEN_BROY);

      return;
    }

    setGreshka(undefined);
    setBroy(String(chislo));

    if (chislo !== view.pageSize) {
      onPageSizeChange(chislo);
    }
  }

  return (
    <>
      <fieldset className="izgled__grupa">
        <legend className="izgled__zaglavie">Колони</legend>

        <div className="izgled__otmetki">
          {columns.map((kolona) => (
            <label className="izgled__otmetka" key={kolona.key}>
              <input
                type="checkbox"
                checked={view.columns[kolona.key] ?? false}
                onChange={(event) => onColumnToggle(kolona.key, event.target.checked)}
              />
              {kolona.header}
            </label>
          ))}
        </div>
      </fieldset>

      {/* Отметките са извън формата: Enter върху отметка би я изпратил.
          `noValidate`, защото съобщението е наше, не на браузъра. */}
      <form
        noValidate
        onSubmit={(event) => {
          event.preventDefault();
          prilozhi();
        }}
      >
        <fieldset className="izgled__grupa">
          <legend className="izgled__zaglavie">Странициране</legend>

          <Pole id={`${id}-broy`} label={`${pageSizeLabel}:`} error={greshka}>
            {(rekviziti) => (
              // Текст, не `type="number"`: числовото поле връща празно при
              // „12а“ и сменя стойността при превъртане с колелцето.
              <input
                {...rekviziti}
                className="forma__vhod"
                type="text"
                inputMode="numeric"
                autoComplete="off"
                value={broy}
                onChange={(event) => {
                  setBroy(event.target.value);
                  setGreshka(undefined);
                }}
              />
            )}
          </Pole>

          <button type="submit" className="forma__but">
            Прилагане
          </button>
        </fieldset>
      </form>
    </>
  );
}
