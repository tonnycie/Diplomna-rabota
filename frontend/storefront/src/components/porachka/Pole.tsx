import type { ReactNode } from 'react';

/**
 * Едно поле от формата: етикет над полето, обяснение под него, грешка ДО него.
 *
 * Три решения, вградени в разметката:
 *
 * Етикетът е ОТДЕЛЕН елемент, не плейсхолдър. Плейсхолдърът изчезва при
 * писане и човекът забравя какво пише — особено при поправка на вече
 * попълнена форма.
 *
 * Обяснението е свързано с `aria-describedby`, за да го чуе и екранният
 * четец. Макетът (решение 5) иска всяко поле да казва ЗАЩО го искаме:
 * телефон без обяснение се чете като подготовка за реклама.
 *
 * Грешката е до полето и конкретна (Р135), не обща лента отгоре. Общото „Моля,
 * попълнете всички полета“ оставя човека да търси кое е празното.
 */
export function Pole({
  id,
  etiket,
  zadalzhitelno = false,
  obyasnenie,
  greshka,
  children,
}: {
  id: string;
  etiket: string;
  zadalzhitelno?: boolean;
  obyasnenie?: ReactNode;
  greshka?: string | null;
  children: (opisva: string | undefined) => ReactNode;
}) {
  const idObyasnenie = obyasnenie ? `${id}-obyasnenie` : null;
  const idGreshka = greshka ? `${id}-greshka` : null;

  // Редът е нарочен: грешката се чете ПРЕДИ обяснението. Човек, който тъкмо е
  // сбъркал, иска да узнае какво, не защо искаме полето.
  const opisva = [idGreshka, idObyasnenie].filter(Boolean).join(' ') || undefined;

  return (
    <div className={greshka ? 'por-f por-f--greshka' : 'por-f'}>
      <label htmlFor={id}>
        {etiket}
        {zadalzhitelno && (
          <>
            {' '}
            <i className="por-f__zvezda" aria-hidden="true">
              *
            </i>
            <span className="sr"> (задължително)</span>
          </>
        )}
      </label>

      {children(opisva)}

      {greshka && (
        <p className="por-f__greshka" id={idGreshka ?? undefined} role="alert">
          {greshka}
        </p>
      )}

      {obyasnenie && (
        <p className="por-f__hint" id={idObyasnenie ?? undefined}>
          {obyasnenie}
        </p>
      )}
    </div>
  );
}

/**
 * Заглавката на секция: номер, заглавие и — по избор — кратка бележка.
 *
 * Номерът е `aria-hidden`: за екранния четец заглавието вече носи реда си
 * през `<h2>`, а „1 Контакт“ прочетено на глас звучи като част от името.
 */
export function Sekciya({
  nomer,
  zaglavie,
  belezhka,
  children,
}: {
  nomer: number;
  zaglavie: string;
  belezhka?: string;
  children: ReactNode;
}) {
  return (
    <section className="por-sek">
      <div className="por-sek__h">
        <i className="por-sek__n" aria-hidden="true">
          {nomer}
        </i>
        <h2 className="por-sek__t">{zaglavie}</h2>
        {belezhka && <span className="por-sek__x">{belezhka}</span>}
      </div>

      <div className="por-sek__b">{children}</div>
    </section>
  );
}
