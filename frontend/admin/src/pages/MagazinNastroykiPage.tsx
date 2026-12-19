import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import { vzemiNastroykiNaMagazina, zapishiNastroykiNaMagazina } from '../api/magazin';
import type { ShopSettings } from '../api/magazin';
import { Pole } from '../components/Pole';
import { FormPage } from '../components/templates/FormPage';

import './Nastroyki.css';

/**
 * Търговските настройки (Етап 10).
 *
 * Засега едно поле. Екранът обаче влиза сега, а не когато полетата станат
 * пет: прагът се чете на ТРИ места на витрината (продуктовата страница,
 * количката, мини количката), и докато няма екран, единственият начин да се
 * смени е през базата.
 */
export function MagazinNastroykiPage() {
  const opashka = useQueryClient();

  const { data, isPending, error } = useQuery({
    queryKey: ['magazin-nastroyki'],
    queryFn: vzemiNastroykiNaMagazina,
  });

  // Пази се като НИЗ, не като число: `<input type="number">` минава през
  // празен низ, докато човекът трие старата стойност, а празното не е нула.
  const [prag, setPrag] = useState('');
  const [osnova, setOsnova] = useState('');
  const [problem, setProblem] = useState<string | null>(null);

  useEffect(() => {
    if (!data) {
      return;
    }

    const stoynost = String(data.freeShippingThreshold);

    setPrag(stoynost);
    setOsnova(stoynost);
  }, [data]);

  const zapis = useMutation({
    mutationFn: (telo: ShopSettings) => zapishiNastroykiNaMagazina(telo),
    onSuccess: (novi) => {
      const stoynost = String(novi.freeShippingThreshold);

      setPrag(stoynost);
      setOsnova(stoynost);
      setProblem(null);
      void opashka.invalidateQueries({ queryKey: ['magazin-nastroyki'] });
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  if (isPending) {
    return <p style={{ color: 'var(--ink2)' }}>Зареждане…</p>;
  }

  if (error || !data) {
    return <p className="taks-forma__problem" role="alert">{opishiGreshka(error)}</p>;
  }

  const chislo = Number(prag.replace(',', '.'));
  const nevalidno = prag.trim() === '' || Number.isNaN(chislo) || chislo < 0;
  const dirty = prag !== osnova;

  return (
    <>
      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      <FormPage
        title="Магазин"
        description="Числата, които посетителят вижда в количката и на продуктовата страница. Пипнати тук, те се сменят навсякъде наведнъж."
        tabs={[
          {
            id: 'dostavka',
            label: 'Доставка',
            content: (
              <>
                <Pole
                  id="prag"
                  label="Праг за безплатна доставка (€)"
                  hint="Нула изключва лентата „остават още … до безплатна доставка“. Под прага количката не обещава сума за доставка — тя зависи от метода, а методите влизат в следващия етап."
                  error={nevalidno ? 'Въведи число, нула или по-голямо.' : undefined}
                >
                  {(pole) => (
                    <input
                      {...pole}
                      className="forma__vhod"
                      type="number"
                      min={0}
                      step="0.01"
                      inputMode="decimal"
                      value={prag}
                      onChange={(sabitie) => setPrag(sabitie.target.value)}
                    />
                  )}
                </Pole>

                <p className="forma__podskazka">
                  Прагът се сравнява с междинната сума <strong>с включено ДДС</strong>,
                  както цените в целия магазин. Сума точно на прага брои за
                  достигнат праг.
                </p>
              </>
            ),
          },
        ]}
        activeTab="dostavka"
        onTabChange={() => undefined}
        dirty={dirty}
        saving={zapis.isPending}
        onSave={() => {
          if (nevalidno) {
            return;
          }

          zapis.mutate({ freeShippingThreshold: chislo });
        }}
        onCancel={() => {
          setPrag(osnova);
          setProblem(null);
        }}
      />
    </>
  );
}
