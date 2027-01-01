import { useEffect, useRef } from 'react';
import type { ReactNode } from 'react';

import { opciiZaRedove } from '../../izgledNaTablica';
import { PoleZaStranica } from '../PoleZaStranica';
import { Stranicirane } from '../Stranicirane';
import './DataTablePage.css';

export interface TableColumn<T> {
  key: string;
  header: string;
  sortable?: boolean;
  align?: 'left' | 'right';
  render: (row: T) => ReactNode;
  /**
   * До заглавието, извън бутона за подредба — подсказка (бутон в бутон е
   * невалиден HTML). Без нея клетката е както досега.
   */
  headerExtra?: ReactNode;
}

export interface DataTablePageProps<T> {
  /**
   * Редът с настройките на изгледа, над заглавието (Р172). Стои и при празен
   * списък: скритите колони и броят на страница не зависят от филтрите.
   */
  settings?: ReactNode;

  title: string;
  /** Бутоните до самото заглавие, на неговия ред (Р175). */
  titleActions?: ReactNode;
  description?: string;
  /** Бутонът горе вдясно — „Нова марка“ и подобни. */
  primaryAction?: ReactNode;
  /** Редът под заглавието: състоянията с броя си и търсачката (Р175). */
  statusBar?: ReactNode;
  /** Допълнителни филтри вляво от търсенето. */
  filters?: ReactNode;

  /** Без `onSearchChange` полето не се рисува: екранът търси другаде. */
  search?: string;
  onSearchChange?: (value: string) => void;
  searchPlaceholder?: string;

  /** Над таблицата: за какво са резултатите (Р175). */
  resultsNote?: ReactNode;
  /**
   * Колко е намерено, с думата: „300 продукта“. С него над таблицата излизат и
   * страниците (Р174); редът под нея остава.
   */
  totalLabel?: (total: number) => string;

  columns: TableColumn<T>[];
  rows: T[];
  rowId: (row: T) => string;
  /** Името на реда за отметката му; без него екранният четец чете ид. */
  rowLabel?: (row: T) => string;

  sortKey: string | null;
  sortAsc: boolean;
  onSort: (key: string) => void;

  /**
   * Отметките по редове. Изключват се за таблица, на която няма масово
   * действие: иначе човек избира редове, появява се лента „Избрани: 3“ и
   * под нея няма нищо за правене.
   */
  selectable?: boolean;
  /**
   * Редът има ли отметка — „Без категория“ в „Анализи“ няма. Без него всеки
   * ред има, а таблицата е буква по буква както досега.
   */
  rowSelectable?: (row: T) => boolean;
  selected?: string[];
  onSelectedChange?: (ids: string[]) => void;
  /**
   * Действията, които се появяват само когато има избрани редове. Без тях
   * лентата „Избрани: N“ не се рисува: екранът сам показва избора си (Р174).
   */
  bulkActions?: ReactNode;

  page: number;
  pageSize: number;
  total: number;
  onPageChange: (page: number) => void;

  emptyTitle?: string;
  emptyHint?: string;

  /**
   * Ключът на колоната, която се оцветява — подредената в „Анализи“.
   * Без него никоя колона не се оцветява и другите екрани не се променят.
   */
  highlightKey?: string;

  /** Сборен ред под редовете, на цялата ширина. Без него таблицата е както досега. */
  summaryRow?: ReactNode;

  /**
   * Долната лента с поле за номер на страница и „Редове на страница“ (Р278,
   * само в „Анализи“). Броят е `pageSize`, смяната го праща тук. Без него
   * лентата е буква по буква както досега.
   */
  redoveNaStranica?: { onSmyana: (broy: number) => void };
}

export function DataTablePage<T>({
  settings,
  title,
  titleActions,
  description,
  primaryAction,
  statusBar,
  filters,
  search = '',
  onSearchChange,
  searchPlaceholder = 'Търси…',
  resultsNote,
  totalLabel,
  columns,
  rows,
  rowId,
  rowLabel,
  sortKey,
  sortAsc,
  onSort,
  selectable = true,
  rowSelectable,
  selected = [],
  onSelectedChange,
  bulkActions,
  page,
  pageSize,
  total,
  onPageChange,
  emptyTitle = 'Няма записи',
  emptyHint = 'Промени филтрите или добави първия запис.',
  highlightKey,
  summaryRow,
  redoveNaStranica,
}: DataTablePageProps<T>) {
  const allRef = useRef<HTMLInputElement>(null);

  const visibleIds = (rowSelectable ? rows.filter(rowSelectable) : rows).map(rowId);
  const allSelected = visibleIds.length > 0 && visibleIds.every((id) => selected.includes(id));
  const someSelected = visibleIds.some((id) => selected.includes(id));

  // Трето състояние на отметката: част от редовете са избрани.
  useEffect(() => {
    if (allRef.current) {
      allRef.current.indeterminate = !allSelected && someSelected;
    }
  }, [allSelected, someSelected]);

  const pages = Math.max(1, Math.ceil(total / pageSize));
  const from = total === 0 ? 0 : (page - 1) * pageSize + 1;
  const to = Math.min(page * pageSize, total);

  function toggleAll() {
    onSelectedChange?.(allSelected ? [] : visibleIds);
  }

  // Двата бутона са еднакви в старата и в новата долна лента.
  const nazad = (
    <button
      type="button"
      className="tabl__butone"
      disabled={page <= 1}
      onClick={() => onPageChange(page - 1)}
    >
      Назад
    </button>
  );

  const napred = (
    <button
      type="button"
      className="tabl__butone"
      disabled={page >= pages}
      onClick={() => onPageChange(page + 1)}
    >
      Напред
    </button>
  );

  function toggleOne(id: string) {
    onSelectedChange?.(
      selected.includes(id) ? selected.filter((item) => item !== id) : [...selected, id],
    );
  }

  return (
    <section className="tabl">
      {settings}

      <header className="tabl__glava">
        <div>
          {titleActions ? (
            <div className="tabl__zaglaven-red">
              <h1 className="tabl__zaglavie">{title}</h1>
              {titleActions}
            </div>
          ) : (
            <h1 className="tabl__zaglavie">{title}</h1>
          )}
          {description && <p className="tabl__opisanie">{description}</p>}
        </div>
        {primaryAction}
      </header>

      {statusBar}

      {/* Без търсене и без филтри лентата не се рисува: празна бяла ивица
          („Роли“ няма нито едното). */}
      {(onSearchChange || filters) && (
        <div className="tabl__lenta">
          {onSearchChange && (
            <input
              type="search"
              className="tabl__tarsene"
              value={search}
              placeholder={searchPlaceholder}
              aria-label={searchPlaceholder}
              onChange={(event) => onSearchChange(event.target.value)}
            />
          )}
          {filters}
        </div>
      )}

      {/* Лентата с масови действия заема място само когато има избрани —
          иначе всеки екран започва с бутони, които не вършат нищо. */}
      {selectable && bulkActions && selected.length > 0 && (
        <div className="tabl__masovi" role="status">
          <span>Избрани: {selected.length}</span>
          <div className="tabl__masovi-deystviya">{bulkActions}</div>
          <button type="button" className="tabl__link" onClick={() => onSelectedChange?.([])}>
            Откажи избора
          </button>
        </div>
      )}

      {totalLabel ? (
        <div className="tabl__nad">
          <div className="tabl__nad-lyavo">{resultsNote}</div>
          <Stranicirane
            label={totalLabel(total)}
            page={page}
            pages={pages}
            onPageChange={onPageChange}
          />
        </div>
      ) : (
        resultsNote
      )}

      {rows.length === 0 ? (
        <div className="tabl__prazno">
          <h2>{emptyTitle}</h2>
          <p>{emptyHint}</p>
        </div>
      ) : (
        <div className="tabl__obvivka">
          <table className="tabl__tablica">
            <thead>
              <tr>
                {selectable && (
                  <th className="tabl__otmetka">
                    <input
                      ref={allRef}
                      type="checkbox"
                      checked={allSelected}
                      onChange={toggleAll}
                      aria-label="Избери всички редове на страницата"
                    />
                  </th>
                )}

                {columns.map((column) => {
                  const active = sortKey === column.key;

                  return (
                    <th
                      key={column.key}
                      className={klasNaKletka(column, highlightKey)}
                      aria-sort={active ? (sortAsc ? 'ascending' : 'descending') : 'none'}
                    >
                      {column.headerExtra ? (
                        <span className="tabl__glava-s-dobavka">
                          {column.sortable ? (
                            <button
                              type="button"
                              className="tabl__sort"
                              onClick={() => onSort(column.key)}
                            >
                              {column.header}
                              <span aria-hidden="true">{active ? (sortAsc ? '↑' : '↓') : '↕'}</span>
                            </button>
                          ) : (
                            column.header
                          )}
                          {column.headerExtra}
                        </span>
                      ) : column.sortable ? (
                        <button
                          type="button"
                          className="tabl__sort"
                          onClick={() => onSort(column.key)}
                        >
                          {column.header}
                          <span aria-hidden="true">{active ? (sortAsc ? '↑' : '↓') : '↕'}</span>
                        </button>
                      ) : (
                        column.header
                      )}
                    </th>
                  );
                })}
              </tr>
            </thead>

            <tbody>
              {rows.map((row) => {
                const id = rowId(row);
                const checked = selected.includes(id);

                return (
                  <tr key={id} className={checked ? 'tabl__red--izbran' : undefined}>
                    {selectable && (
                      <td className="tabl__otmetka">
                        {(!rowSelectable || rowSelectable(row)) && (
                          <input
                            type="checkbox"
                            checked={checked}
                            onChange={() => toggleOne(id)}
                            aria-label={rowLabel ? `Избери ${rowLabel(row)}` : `Избери ред ${id}`}
                          />
                        )}
                      </td>
                    )}

                    {columns.map((column) => (
                      <td
                        key={column.key}
                        className={klasNaKletka(column, highlightKey)}
                      >
                        {column.render(row)}
                      </td>
                    ))}
                  </tr>
                );
              })}
            </tbody>

            {summaryRow && (
              <tfoot>
                <tr className="tabl__sbor">
                  <td colSpan={columns.length + (selectable ? 1 : 0)}>{summaryRow}</td>
                </tr>
              </tfoot>
            )}
          </table>
        </div>
      )}

      <footer className="tabl__stranici">
        <span className="tabl__broyach">
          Показани {from}–{to} от {total}
        </span>

        {redoveNaStranica ? (
          <>
            {/* „Назад“ · „Страница [1] от 2“ · „Напред“: номерът се пише (Р278). */}
            <div className="tabl__butoni tabl__butoni--s-pole">
              {nazad}

              <span className="tabl__stranica">
                <span aria-hidden="true">Страница</span>
                <PoleZaStranica page={page} pages={pages} onPageChange={onPageChange} />
              </span>

              {napred}
            </div>

            <label className="tabl__redove">
              <span>Редове на страница</span>
              <select
                value={pageSize}
                onChange={(event) => redoveNaStranica.onSmyana(Number(event.target.value))}
              >
                {opciiZaRedove(pageSize).map((broy) => (
                  <option key={broy} value={broy}>{broy}</option>
                ))}
              </select>
            </label>
          </>
        ) : (
          <div className="tabl__butoni">
            {nazad}

            <span className="tabl__broyach">
              Страница {page} от {pages}
            </span>

            {napred}
          </div>
        )}
      </footer>
    </section>
  );
}

/** Дясно подравняване и оцветяване (само при подаден `highlightKey`). */
function klasNaKletka<T>(column: TableColumn<T>, highlightKey: string | undefined): string | undefined {
  const klasove = [
    column.align === 'right' ? 'tabl__dyasno' : '',
    highlightKey !== undefined && column.key === highlightKey ? 'tabl__ocvetena' : '',
  ].filter(Boolean);

  return klasove.length > 0 ? klasove.join(' ') : undefined;
}
