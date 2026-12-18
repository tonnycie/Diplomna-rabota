import { useId, useState, type ReactNode } from 'react';

import { ApiError } from '../../api/client';

/**
 * Общите части на формите в профилната зона (Етап 9).
 *
 * Достъпност: всяко поле има истински `<label>` (не placeholder вместо етикет),
 * грешката е свързана с полето през `aria-describedby`, а не само оцветена, и
 * `autocomplete` е зададен — мениджърът на пароли трябва да знае кое поле какво
 * е, инак предлага имейла в полето за парола.
 */

export function Pole({
  etiket,
  stoynost,
  promeni,
  vid = 'text',
  avtomatichno,
  zadalzhitelno = false,
  pomosht,
  greshka,
}: {
  etiket: string;
  stoynost: string;
  promeni: (nova: string) => void;
  vid?: 'text' | 'email' | 'password' | 'tel';
  avtomatichno?: string;
  zadalzhitelno?: boolean;
  pomosht?: string;
  greshka?: string;
}) {
  const id = useId();
  const pomoshtId = `${id}-pomosht`;
  const greshkaId = `${id}-greshka`;

  const opisano = [pomosht ? pomoshtId : null, greshka ? greshkaId : null]
    .filter((red) => red !== null)
    .join(' ');

  return (
    <div className="pf-pole">
      <label htmlFor={id}>
        {etiket}
        {zadalzhitelno ? <span aria-hidden="true"> *</span> : null}
      </label>

      <input
        id={id}
        type={vid}
        value={stoynost}
        onChange={(sabitie) => promeni(sabitie.target.value)}
        autoComplete={avtomatichno}
        required={zadalzhitelno}
        aria-describedby={opisano === '' ? undefined : opisano}
        aria-invalid={greshka ? true : undefined}
      />

      {pomosht ? (
        <p className="pf-pomosht" id={pomoshtId}>
          {pomosht}
        </p>
      ) : null}

      {greshka ? (
        <p className="pf-greshka-pole" id={greshkaId}>
          {greshka}
        </p>
      ) : null}
    </div>
  );
}

/**
 * Полето за парола с бутон „покажи“. Второ поле за потвърждение НЯМА — макетът
 * за потвърждението на поръчката го казва изрично, и проучванията го потвърждават:
 * видимостта решава същия проблем, а второто поле удвоява работата и грешките.
 */
export function PoleParola({
  etiket,
  stoynost,
  promeni,
  avtomatichno,
  pomosht,
  greshka,
}: {
  etiket: string;
  stoynost: string;
  promeni: (nova: string) => void;
  avtomatichno: 'new-password' | 'current-password';
  pomosht?: string;
  greshka?: string;
}) {
  const [vidima, setVidima] = useState(false);

  return (
    <div className="pf-parola">
      <Pole
        etiket={etiket}
        stoynost={stoynost}
        promeni={promeni}
        vid={vidima ? 'text' : 'password'}
        avtomatichno={avtomatichno}
        zadalzhitelno
        pomosht={pomosht}
        greshka={greshka}
      />

      <button
        type="button"
        className="pf-oko"
        onClick={() => setVidima((predi) => !predi)}
        aria-pressed={vidima}
      >
        {vidima ? 'Скрий' : 'Покажи'}
      </button>
    </div>
  );
}

/**
 * Съобщение за грешка над формата. `role="alert"` нарочно: екранният четец
 * трябва да го прочете, щом се появи, иначе човек, който не гледа екрана,
 * натиска бутона втори път и не разбира защо нищо не става.
 */
export function Greshka({ tekst }: { tekst: string | null }) {
  if (tekst === null) {
    return null;
  }

  return (
    <p className="pf-greshka" role="alert">
      {tekst}
    </p>
  );
}

export function Uspeh({ tekst }: { tekst: string | null }) {
  if (tekst === null) {
    return null;
  }

  return (
    <p className="pf-uspeh" role="status">
      {tekst}
    </p>
  );
}

export function Karta({ zaglavie, children }: { zaglavie: string; children: ReactNode }) {
  return (
    <section className="pf-karta">
      <h1>{zaglavie}</h1>
      {children}
    </section>
  );
}

/**
 * Текстът на грешката от API-то. Валидационните грешки идват по поле; първото
 * съобщение е по-полезно от общото „Проверете данните“, защото казва КОЕ е
 * сгрешено.
 */
export function tekstNaGreshka(greshka: unknown): string {
  if (greshka instanceof ApiError) {
    const poPole = Object.values(greshka.errors ?? {})
      .flat()
      .at(0);

    return poPole ?? greshka.message;
  }

  return 'Нещо се обърка. Опитай пак.';
}
