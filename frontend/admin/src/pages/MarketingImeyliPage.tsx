import { useEffect, useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import { smeniPismo, vzemiPismata, vzemiPregledNaPismo } from '../api/marketing';
import type { MarketingEmail } from '../api/marketing';

import '../components/templates/FormPage.css';

// Съобщенията и прозорецът ползват класове от листовете на продуктите и
// поръчките — същите образци, същите дрехи.
import './Produkti.css';
import './Porachki.css';
import './MarketingImeyli.css';

/**
 * „Маркетинг → Имейли“ (решение 11): всички системни писма на едно място —
 * кое до кого отива, кога тръгва, включено ли е, и как изглежда с примерни
 * данни. Ключът важи само за клиентските писма; тези за сигурност са с
 * катинарче.
 */
export function MarketingImeyliPage() {
  const kesh = useQueryClient();

  const [saobshtenie, setSaobshtenie] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [pregled, setPregled] = useState<MarketingEmail | null>(null);

  const { data, isPending, error } = useQuery({
    queryKey: ['marketing', 'pisma'],
    queryFn: vzemiPismata,
  });

  const smyana = useMutation({
    mutationFn: ({ kind, enabled }: { kind: string; enabled: boolean }) =>
      smeniPismo(kind, enabled),
    onSuccess: async (nov) => {
      setProblem(null);
      setSaobshtenie(
        nov.enabled ? `„${nov.name}“ е включено.` : `„${nov.name}“ е изключено.`,
      );
      await kesh.invalidateQueries({ queryKey: ['marketing'] });
    },
    onError: (greshka) => {
      setSaobshtenie(null);
      setProblem(opishiGreshka(greshka, 'Няма такова писмо.'));
    },
  });

  if (isPending) {
    return <p className="detayl__meta">Зареждане…</p>;
  }

  if (error || !data) {
    return (
      <p className="forma__greshka" role="alert">
        {error ? opishiGreshka(error) : 'Списъкът не се зареди.'}
      </p>
    );
  }

  return (
    <section className="tabl">
      <header className="tabl__glava">
        <div>
          <h1 className="tabl__zaglavie">Имейли</h1>
          <p className="tabl__opisanie">
            Всички писма, които магазинът праща. Изключеното писмо не тръгва —
            нито от единичната смяна, нито от масовата. Писмата за сигурност не
            се изключват.
          </p>
        </div>
      </header>

      <p className="prod-saobshtenie" role="status">
        {saobshtenie}
      </p>

      {problem && (
        <p className="forma__greshka" role="alert">
          {problem}
        </p>
      )}

      <div className="tabl__obvivka">
        <table className="tabl__tablica">
          <thead>
            <tr>
              <th>Писмо</th>
              <th>До кого</th>
              <th>Кога тръгва</th>
              <th>Състояние</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {data.map((pismo) => (
              <tr key={pismo.kind}>
                <td>
                  <div>{pismo.name}</div>
                  <div className="mark-drebno">{pismo.description}</div>
                </td>
                <td>{pismo.to}</td>
                <td>{pismo.trigger}</td>
                <td>
                  {pismo.locked ? (
                    // Катинарчето с подсказка ЗАЩО: ключ, който просто липсва,
                    // изглежда като дефект.
                    <span
                      className="mark-katinar"
                      title="Писмо за сигурност: без него човек не може да си върне достъпа."
                    >
                      <svg aria-hidden="true" width="14" height="14" viewBox="0 0 24 24"
                        fill="none" stroke="currentColor" strokeWidth={2}
                        strokeLinecap="round" strokeLinejoin="round">
                        <rect x="3" y="11" width="18" height="11" rx="2" />
                        <path d="M7 11V7a5 5 0 0 1 10 0v4" />
                      </svg>
                      винаги включено
                    </span>
                  ) : (
                    <label className="mark-klyuch">
                      <input
                        type="checkbox"
                        checked={pismo.enabled}
                        disabled={smyana.isPending}
                        onChange={(sabitie) =>
                          smyana.mutate({ kind: pismo.kind, enabled: sabitie.target.checked })}
                      />
                      {pismo.enabled ? 'включено' : 'изключено'}
                    </label>
                  )}
                </td>
                <td className="por-det__dyasno">
                  <button
                    type="button"
                    className="forma__but forma__but--tih"
                    aria-haspopup="dialog"
                    onClick={() => setPregled(pismo)}
                  >
                    Преглед
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {/* Рисува се само докато е отворен: затворен преглед не държи заявка. */}
      {pregled !== null && (
        <PregledNaPismo pismo={pregled} onClose={() => setPregled(null)} />
      )}
    </section>
  );
}

function PregledNaPismo({ pismo, onClose }: { pismo: MarketingEmail; onClose: () => void }) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  const { data, isPending, error } = useQuery({
    queryKey: ['marketing', 'pregled', pismo.kind],
    queryFn: () => vzemiPregledNaPismo(pismo.kind),
  });

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  return (
    <dialog
      ref={dialogRef}
      className="mark-pregled"
      aria-label={`Преглед на „${pismo.name}“`}
      onClose={onClose}
    >
      <header className="por-pregled__glava">
        <h2 className="por-pregled__zaglavie">{pismo.name}</h2>

        <button
          type="button"
          className="por-pregled__zatvori"
          aria-label="Затваряне"
          onClick={() => dialogRef.current?.close()}
        >
          ×
        </button>
      </header>

      <p className="mark-drebno">
        Примерни данни — така изглежда писмото в пощата на получателя.
      </p>

      {error && (
        <p className="forma__greshka" role="alert">
          {opishiGreshka(error)}
        </p>
      )}

      {isPending && !error && <p className="mark-drebno">Зареждане…</p>}

      {data !== undefined && (
        // `srcDoc` в iframe: писмото е цяла HTML страница със свои стилове и
        // не бива да се смесва с тези на панела.
        <iframe className="mark-pregled__ramka" title={`Писмо „${pismo.name}“`} srcDoc={data} />
      )}
    </dialog>
  );
}
