import { useState } from 'react';
import { useMutation } from '@tanstack/react-query';

import { smeniParola } from '../api/auth';
import { ApiError } from '../api/client';
import { useAuth } from '../auth/AuthProvider';
import { Pole } from '../components/Pole';
import { DetailRed } from '../components/templates/DetailPage';
import '../components/templates/DetailPage.css';
import '../components/templates/FormPage.css';

export function ProfilPage() {
  const { user } = useAuth();

  const [tekushta, setTekushta] = useState('');
  const [nova, setNova] = useState('');
  const [potvarzhdenie, setPotvarzhdenie] = useState('');
  const [greshka, setGreshka] = useState<string | null>(null);
  const [uspeh, setUspeh] = useState<string | null>(null);

  const smyana = useMutation({
    mutationFn: () => smeniParola(tekushta, nova),
    onSuccess: () => {
      setTekushta('');
      setNova('');
      setPotvarzhdenie('');
      setGreshka(null);

      // Текущата сесия остава жива нарочно (решение от 1.6): човекът тъкмо
      // е доказал, че знае старата парола, и няма причина да го изхвърляме.
      setUspeh('Паролата е сменена. Отворените сесии на други устройства паднаха, тази остава.');
    },
    onError: (problem: unknown) => {
      setUspeh(null);
      setGreshka(opishiGreshka(problem));
    },
  });

  function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (nova !== potvarzhdenie) {
      setUspeh(null);
      setGreshka('Двете нови пароли не съвпадат.');
      return;
    }

    setGreshka(null);
    setUspeh(null);
    smyana.mutate();
  }

  return (
    <article className="detayl">
      <header className="detayl__glava">
        <h1 className="detayl__zaglavie">Моят профил</h1>
      </header>

      <div className="detayl__reshetka">
        <div className="detayl__osnovno">
          <section className="detayl__sekciya">
            <h2 className="detayl__podzaglavie">Данни</h2>

            <dl style={{ margin: 0 }}>
              <DetailRed label="Имейл">{user?.email ?? '—'}</DetailRed>
              <DetailRed label="Име">
                {[user?.firstName, user?.lastName].filter(Boolean).join(' ') || '—'}
              </DetailRed>
              <DetailRed label="Роля">{user?.roles.join(', ') || '—'}</DetailRed>
            </dl>

            {/* Името и ролята се сменят от администратор, не оттук: ролята
                сама по себе си е достъп, а достъпът не се дава сам. */}
            <p className="forma__podskazka" style={{ marginTop: 12 }}>
              Името и ролята се сменят от администратор.
            </p>
          </section>

          <section className="detayl__sekciya">
            <h2 className="detayl__podzaglavie">Смяна на паролата</h2>

            <form className="forma" onSubmit={onSubmit}>
              {greshka && (
                <p className="forma__greshka" role="alert">
                  {greshka}
                </p>
              )}

              {uspeh && (
                <p className="detayl__belezhka" role="status">
                  {uspeh}
                </p>
              )}

              <Pole id="tekushta" label="Текуща парола" required>
                {(rekviziti) => (
                  <input
                    {...rekviziti}
                    className="forma__vhod"
                    type="password"
                    autoComplete="current-password"
                    required
                    value={tekushta}
                    onChange={(event) => setTekushta(event.target.value)}
                  />
                )}
              </Pole>

              <Pole
                id="nova"
                label="Нова парола"
                required
                hint="Поне 10 знака, с главна и малка буква, цифра и знак като ! или -"
              >
                {(rekviziti) => (
                  <input
                    {...rekviziti}
                    className="forma__vhod"
                    type="password"
                    autoComplete="new-password"
                    required
                    value={nova}
                    onChange={(event) => setNova(event.target.value)}
                  />
                )}
              </Pole>

              <Pole id="potvarzhdenie" label="Повтори новата парола" required>
                {(rekviziti) => (
                  <input
                    {...rekviziti}
                    className="forma__vhod"
                    type="password"
                    autoComplete="new-password"
                    required
                    value={potvarzhdenie}
                    onChange={(event) => setPotvarzhdenie(event.target.value)}
                  />
                )}
              </Pole>

              <button
                type="submit"
                className="detayl__but detayl__but--glaven"
                disabled={smyana.isPending}
              >
                {smyana.isPending ? 'Записване…' : 'Смени паролата'}
              </button>
            </form>
          </section>
        </div>

        <aside className="detayl__strana">
          <div className="detayl__karta">
            <h2 className="detayl__podzaglavie">Какво става при смяна</h2>

            <ul style={{ margin: 0, paddingLeft: 18, color: 'var(--ink2)', fontSize: 13.5, lineHeight: 1.6 }}>
              <li>Другите устройства излизат при следващото подновяване.</li>
              <li>Това устройство остава влязло.</li>
              <li>Смяната влиза в дневника — без самата парола, разбира се.</li>
            </ul>
          </div>
        </aside>
      </div>
    </article>
  );
}

function opishiGreshka(problem: unknown): string {
  if (!(problem instanceof ApiError)) {
    return 'Нещо се обърка. Опитай пак след малко.';
  }

  if (problem.status === 429) {
    return 'Прекалено много опити. Изчакай малко и опитай пак.';
  }

  // Сървърът различава „грешна текуща парола“ от „новата е слаба“ и праща
  // съставено съобщение от правилата на Identity. То е по-точно от всичко,
  // което панелът би могъл да отгатне.
  return problem.message;
}
