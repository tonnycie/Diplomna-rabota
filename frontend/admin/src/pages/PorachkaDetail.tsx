import { useState } from 'react';
import { useParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { logoNaKurier } from '@shared/kurieri';

import { opishiGreshka } from '../api/greshki';
import {
  CVYAT_NA_SASTOYANIE,
  IMENA_NA_PLASHTANIYA,
  IMENA_NA_SASTOYANIYA,
  PLASHTANIYA,
  SASTOYANIYA,
  dobaviBelezhka,
  kogaTochno,
  pari,
  samoDenyat,
  smeniPlashtane,
  smeniSastoyanie,
  vzemiPorachka,
  zadayKurier,
  zadayTovaritelnica,
} from '../api/porachki';
import type { OrderDetail } from '../api/porachki';
import { DetailPage, DetailRed } from '../components/templates/DetailPage';
import type { DetailAction, DetailSection, StatusTon } from '../components/templates/DetailPage';
import { Znak } from './PorachkiPage';

import '../components/templates/FormPage.css';
import './Porachki.css';

/** Видовете движения на български — същият речник като в склада. */
const VIDOVE_DVIZHENIYA: Record<string, string> = {
  Order: 'поръчка',
  Cancel: 'отказ',
  Return: 'връщане',
  Adjustment: 'корекция',
  Writeoff: 'отписване',
};

const TONOVE: Record<string, StatusTon> = {
  nova: 'chakane',
  raboti: 'chakane',
  gotova: 'uspeh',
  spryana: 'greshka',
};

export function PorachkaDetail() {
  const { id = '' } = useParams();
  const opashka = useQueryClient();

  const [tab, setTab] = useState('porachka');
  const [problem, setProblem] = useState<string | null>(null);
  const [belezhka, setBelezhka] = useState('');
  const [tovaritelnica, setTovaritelnica] = useState<string | null>(null);

  const { data, isPending, error } = useQuery({
    queryKey: ['porachka', id],
    queryFn: () => vzemiPorachka(id),
  });

  /**
   * Всяко действие връща ЦЕЛИЯ детайл.
   *
   * Затова не се прави второ четене: отговорът вече носи новото състояние,
   * новия дневник и новите движения. Второ четене би показало същото с едно
   * мигане между двете.
   */
  function sled(nov: OrderDetail) {
    setProblem(null);
    setTovaritelnica(null);
    opashka.setQueryData(['porachka', id], nov);
    void opashka.invalidateQueries({ queryKey: ['porachki'] });
  }

  function pri(greshka: unknown) {
    setProblem(opishiGreshka(greshka));
  }

  const prehod = useMutation({
    mutationFn: ({ status, note }: { status: string; note?: string | null }) =>
      smeniSastoyanie(id, status, note),
    onSuccess: sled,
    onError: pri,
  });

  const plashtane = useMutation({
    mutationFn: (sastoyanie: string) => smeniPlashtane(id, sastoyanie),
    onSuccess: sled,
    onError: pri,
  });

  const nomerat = useMutation({
    mutationFn: (nomer: string | null) => zadayTovaritelnica(id, nomer),
    onSuccess: sled,
    onError: pri,
  });

  const belezhkata = useMutation({
    mutationFn: (tekst: string) => dobaviBelezhka(id, tekst),
    onSuccess: (nov) => {
      setBelezhka('');
      sled(nov);
    },
    onError: pri,
  });

  if (isPending) {
    return <p className="detayl__meta">Зареждане…</p>;
  }

  if (error || !data) {
    return (
      <p className="por-deyst__problem" role="alert">
        {error ? opishiGreshka(error) : 'Поръчката не се зареди.'}
      </p>
    );
  }

  const zaeto = prehod.isPending || plashtane.isPending || nomerat.isPending;

  /**
   * Бутоните идват от `vazmozhni` — списъка, който СЪРВЪРЪТ дава.
   *
   * Панелът не държи свой препис на таблицата с преходите: препис, който се
   * разминава, значи бутон, който връща грешка.
   */
  const deystviya: DetailAction[] = data.vazmozhni.map((kam) => ({
    label: nadpisNaPrehoda(kam),
    variant: kam === SASTOYANIYA.otkazana || kam === SASTOYANIYA.vrasteno ? 'opasen' : 'glaven',
    onClick: () => {
      // Отказът и връщането искат причина: „отказана“ без думи е загадка и за
      // клиента, който получава писмото, и за търговеца след месец.
      if (kam === SASTOYANIYA.otkazana || kam === SASTOYANIYA.vrasteno) {
        const prichina = window.prompt(
          kam === SASTOYANIYA.otkazana
            ? 'Защо се отказва поръчката? Текстът влиза в писмото до клиента.'
            : 'Защо се връща поръчката?',
        );

        if (prichina === null || prichina.trim() === '') {
          return;
        }

        prehod.mutate({ status: kam, note: prichina.trim() });
        return;
      }

      prehod.mutate({ status: kam });
    },
  }));

  const sekcii: DetailSection[] = [
    {
      id: 'porachka',
      title: 'Поръчка',
      content: <Redove data={data} />,
    },
    {
      id: 'klient',
      title: 'Клиент',
      content: <Klient data={data} />,
    },
    {
      id: 'obrabotka',
      title: 'Обработка',
      content: (
        <Obrabotka
          data={data}
          nomer={tovaritelnica}
          onNomer={setTovaritelnica}
          onZapishi={(nomer) => nomerat.mutate(nomer)}
          zaeto={zaeto}
          onPlashtane={(sastoyanie) => plashtane.mutate(sastoyanie)}
        />
      ),
    },
    {
      id: 'belezhki',
      title: `Бележки (${data.belezhki.length})`,
      content: (
        <Belezhki
          data={data}
          tekst={belezhka}
          onTekst={setBelezhka}
          zaeto={belezhkata.isPending}
          onDobavi={() => belezhkata.mutate(belezhka.trim())}
        />
      ),
    },
  ];

  const cvyat = CVYAT_NA_SASTOYANIE[data.red.status] ?? 'nova';

  return (
    <>
      {problem && (
        <p className="por-deyst__problem" role="alert">
          {problem}
        </p>
      )}

      <DetailPage
        backTo="/porachki"
        backLabel="Поръчки"
        title={data.red.number}
        status={{
          label: IMENA_NA_SASTOYANIYA[data.red.status] ?? data.red.status,
          tone: TONOVE[cvyat] ?? 'neutralen',
        }}
        meta={
          <>
            {kogaTochno(data.red.createdAt)} · {data.red.customerName} · {pari(data.red.total)}
            {data.invoiceNumber !== null && <> · фактура № {data.invoiceNumber}</>}
          </>
        }
        tabbed
        activeTab={tab}
        onTabChange={setTab}
        sections={sekcii}
        actions={deystviya}
        note={
          data.vazmozhni.length === 0
            ? 'Поръчката е приключила — няма накъде да тръгне.'
            : undefined
        }
        history={data.istoriya
          .slice()
          .reverse()
          .map((red) => ({
            id: red.id,
            when: kogaTochno(red.createdAt),
            who: red.userEmail ?? 'системата',
            what:
              red.fromStatus === ''
                ? 'Поръчката е направена'
                : `${IMENA_NA_SASTOYANIYA[red.fromStatus] ?? red.fromStatus} → ${
                    IMENA_NA_SASTOYANIYA[red.toStatus] ?? red.toStatus
                  }`,
          }))}
      />
    </>
  );
}

/** „Приеми“, „Отбележи като изпратена“ — глагол, не име на състояние. */
function nadpisNaPrehoda(kam: string): string {
  switch (kam) {
    case SASTOYANIYA.prieta:
      return 'Приеми';
    case SASTOYANIYA.izpratena:
      return 'Отбележи като изпратена';
    case SASTOYANIYA.dostavena:
      return 'Отбележи като доставена';
    case SASTOYANIYA.otkazana:
      return 'Откажи поръчката';
    case SASTOYANIYA.vrasteno:
      return 'Отбележи като върната';
    default:
      return IMENA_NA_SASTOYANIYA[kam] ?? kam;
  }
}

// --- Таб „Поръчка“ ----------------------------------------------------------

function Redove({ data }: { data: OrderDetail }) {
  return (
    <>
      <table className="por-det__redove">
        <thead>
          <tr>
            <th>Продукт</th>
            <th className="por-det__dyasno">Брой</th>
            <th className="por-det__dyasno">Цена</th>
            <th className="por-det__dyasno">Общо</th>
          </tr>
        </thead>
        <tbody>
          {data.redove.map((red) => (
            <tr key={red.id}>
              <td>
                <div>{red.productName}</div>
                {red.variantLabel !== null && (
                  <div className="por-sp__drebno">{red.variantLabel}</div>
                )}
                {red.sku !== null && <div className="por-sp__drebno">№ {red.sku}</div>}
                {red.engravingText !== null && (
                  <div className="por-sp__drebno">гравиране: „{red.engravingText}“</div>
                )}
              </td>
              <td className="por-det__dyasno">{red.quantity}</td>
              <td className="por-det__dyasno">{pari(red.unitPrice)}</td>
              <td className="por-det__dyasno">{pari(red.lineTotal)}</td>
            </tr>
          ))}
        </tbody>
      </table>

      <div className="por-det__sumi">
        <div className="por-det__suma">
          <span>Междинна сума</span>
          <span>{pari(data.sumi.subtotal)}</span>
        </div>

        {data.sumi.discount > 0 && (
          <div className="por-det__suma">
            <span>
              Отстъпка
              {data.sumi.couponCode !== null && ` (${data.sumi.couponCode})`}
            </span>
            <span>−{pari(data.sumi.discount)}</span>
          </div>
        )}

        <div className="por-det__suma">
          <span>
            Доставка
            {/* Както в магазина: надбавката на класа е вътре в цената (Р319). */}
            {data.dostavka.shippingSurcharge > 0 && (
              <span className="por-sp__drebno">
                {' '}
                вкл. {pari(data.dostavka.shippingSurcharge)}
                {data.dostavka.shippingClassName !== null && ` за „${data.dostavka.shippingClassName}“`}
              </span>
            )}
          </span>
          <span>{data.sumi.shippingCost === 0 ? 'безплатна' : pari(data.sumi.shippingCost)}</span>
        </div>

        <div className="por-det__suma por-det__suma--obshto">
          <span>Общо</span>
          <span>{pari(data.sumi.total)}</span>
        </div>

        {/* Данъчната разбивка е долу и дребно: тя е за счетоводството, а
            търговецът гледа крайната сума. */}
        {data.sumi.vatRate > 0 ? (
          <>
            <div className="por-det__suma por-sp__drebno">
              <span>Данъчна основа</span>
              <span>{pari(data.sumi.netAmount)}</span>
            </div>
            <div className="por-det__suma por-sp__drebno">
              <span>ДДС {Math.round(data.sumi.vatRate * 100)}%</span>
              <span>{pari(data.sumi.taxAmount)}</span>
            </div>
          </>
        ) : (
          // Без регистрация по ДДС (ставка 0, Р321) — както във фактурата.
          <div className="por-det__suma por-sp__drebno">
            <span>ДДС не е начислен (чл. 113, ал. 9 от ЗДДС)</span>
          </div>
        )}
      </div>
    </>
  );
}

// --- Таб „Клиент“ ------------------------------------------------------------

function Klient({ data }: { data: OrderDetail }) {
  const { klient, dostavka } = data;

  return (
    <dl>
      <DetailRed label="Име">{klient.customerName}</DetailRed>
      <DetailRed label="Имейл">
        <a href={`mailto:${klient.email}`}>{klient.email}</a>
      </DetailRed>
      <DetailRed label="Телефон">
        <a href={`tel:${klient.phone.replace(/\s/g, '')}`}>{klient.phone}</a>
      </DetailRed>
      <DetailRed label="Профил">
        {klient.userId === null ? 'поръчка на гост' : 'има профил'}
      </DetailRed>

      <DetailRed label="Доставка">
        {dostavka.shippingName}
        {dostavka.officeLabel !== null && (
          <div className="por-det__ofis">
            {/* Логото на куриера до офиса, както в „Готово“ (5.3). */}
            {dostavka.carrier !== null && <LogoNaKurier kurier={dostavka.carrier} />}
            <span>{dostavka.officeLabel}</span>
          </div>
        )}
        {dostavka.street !== null && (
          <div>
            {dostavka.street}, {dostavka.postalCode} {dostavka.city}
          </div>
        )}
      </DetailRed>

      <DetailRed label="Обещан срок">
        {samoDenyat(dostavka.deliveryFrom)} – {samoDenyat(dostavka.deliveryTo)}
      </DetailRed>

      {dostavka.note !== null && <DetailRed label="Бележка">{dostavka.note}</DetailRed>}

      <DetailRed label="Фактура">
        {!klient.wantsInvoice ? (
          'не е поискана'
        ) : (
          <>
            <div>{klient.companyName}</div>
            {klient.vatNumber !== null && <div>ЕИК/ДДС: {klient.vatNumber}</div>}
            {klient.companyDetails !== null && <div>{klient.companyDetails}</div>}
          </>
        )}
      </DetailRed>
    </dl>
  );
}

// --- Таб „Обработка“ ----------------------------------------------------------

function Obrabotka({
  data,
  nomer,
  onNomer,
  onZapishi,
  zaeto,
  onPlashtane,
}: {
  data: OrderDetail;
  nomer: string | null;
  onNomer: (stoynost: string | null) => void;
  onZapishi: (stoynost: string | null) => void;
  zaeto: boolean;
  onPlashtane: (sastoyanie: string) => void;
}) {
  const { dostavka, plashtane } = data;

  // Полето започва от записания номер; `null` значи „още не е пипано“.
  const stoynost = nomer ?? dostavka.trackingNumber ?? '';

  return (
    <>
      <h3 className="detayl__podzaglavie">Товарителница</h3>

      <div className="por-deyst">
        <input
          type="text"
          className="por-sp__filtar"
          value={stoynost}
          placeholder="Номер от куриера"
          aria-label="Номер на товарителницата"
          onChange={(sabitie) => onNomer(sabitie.target.value)}
        />

        <button
          type="button"
          className="forma__but"
          disabled={zaeto || stoynost.trim() === (dostavka.trackingNumber ?? '')}
          onClick={() => onZapishi(stoynost.trim() === '' ? null : stoynost.trim())}
        >
          Запиши
        </button>

        {dostavka.trackingUrl !== null && (
          <a href={dostavka.trackingUrl} target="_blank" rel="noreferrer">
            Проследи пратката
          </a>
        )}
      </div>

      <PlatenoNaKuriera data={data} />

      <h3 className="detayl__podzaglavie">Плащане</h3>

      <dl>
        <DetailRed label="Начин">{plashtane.paymentName}</DetailRed>
        <DetailRed label="Състояние">
          {IMENA_NA_PLASHTANIYA[plashtane.paymentState] ?? plashtane.paymentState}
        </DetailRed>
        {plashtane.paymentReference !== null && (
          <DetailRed label="Референция">{plashtane.paymentReference}</DetailRed>
        )}
      </dl>

      {/* Състоянието на плащането се сменя РЪЧНО (Р158): при банков превод
          някой гледа сметката, а автоматично „платено“, което не е платено, е
          по-скъпо от ръчната работа. */}
      <div className="por-deyst">
        {Object.values(PLASHTANIYA)
          .filter((stoynost) => stoynost !== plashtane.paymentState)
          .map((stoynost) => (
            <button
              key={stoynost}
              type="button"
              className="forma__but forma__but--tih"
              disabled={zaeto}
              onClick={() => onPlashtane(stoynost)}
            >
              {IMENA_NA_PLASHTANIYA[stoynost]}
            </button>
          ))}
      </div>

      <h3 className="detayl__podzaglavie">Разказът</h3>

      <ol className="por-taym">
        {data.istoriya.map((red) => (
          <li key={red.id} className="por-taym__red">
            <div className="por-taym__koga">
              {kogaTochno(red.createdAt)} · {red.userEmail ?? 'системата'}
            </div>
            <div className="por-taym__kakvo">
              {red.fromStatus === '' ? (
                'Поръчката е направена'
              ) : (
                <>
                  {IMENA_NA_SASTOYANIYA[red.fromStatus] ?? red.fromStatus} →{' '}
                  <Znak sastoyanie={red.toStatus} />
                </>
              )}
            </div>
            {red.note !== null && <div className="por-taym__belezhka">{red.note}</div>}
          </li>
        ))}
      </ol>

      <h3 className="detayl__podzaglavie">Склад</h3>

      {data.dvizheniya.length === 0 ? (
        <p className="por-sp__drebno">Няма движения по тази поръчка.</p>
      ) : (
        <table className="por-det__redove">
          <thead>
            <tr>
              <th>Какво</th>
              <th>Вариант</th>
              <th className="por-det__dyasno">Промяна</th>
              <th className="por-det__dyasno">След</th>
            </tr>
          </thead>
          <tbody>
            {data.dvizheniya.map((red) => (
              <tr key={red.id}>
                <td>
                  <div>{VIDOVE_DVIZHENIYA[red.kind] ?? red.kind}</div>
                  <div className="por-sp__drebno">{kogaTochno(red.createdAt)}</div>
                </td>
                <td>
                  <div>{red.productName}</div>
                  {red.variantLabel !== null && (
                    <div className="por-sp__drebno">{red.variantLabel}</div>
                  )}
                </td>
                <td className="por-det__dyasno">
                  {red.quantity > 0 ? `+${red.quantity}` : red.quantity}
                </td>
                <td className="por-det__dyasno">{red.stockAfter}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </>
  );
}

// --- Таб „Бележки“ --------------------------------------------------------------

function Belezhki({
  data,
  tekst,
  onTekst,
  zaeto,
  onDobavi,
}: {
  data: OrderDetail;
  tekst: string;
  onTekst: (stoynost: string) => void;
  zaeto: boolean;
  onDobavi: () => void;
}) {
  return (
    <>
      <div className="por-bel__forma">
        <label htmlFor="por-bel-nova" className="por-bel__avtor">
          Вътрешна бележка — клиентът не я вижда. Не се трие и не се редактира.
        </label>

        <textarea
          id="por-bel-nova"
          className="por-bel__pole"
          value={tekst}
          placeholder="Клиентът се обади, че ще я вземе в събота."
          onChange={(sabitie) => onTekst(sabitie.target.value)}
        />

        <div>
          <button
            type="button"
            className="forma__but"
            disabled={zaeto || tekst.trim() === ''}
            onClick={onDobavi}
          >
            Добави
          </button>
        </div>
      </div>

      {data.belezhki.length === 0 ? (
        <p className="por-sp__drebno">Още няма бележки.</p>
      ) : (
        <div>
          {data.belezhki.map((red) => (
            <div key={red.id} className="por-bel__red">
              <div className="por-bel__avtor">
                {kogaTochno(red.createdAt)} · {red.userEmail ?? 'системата'}
              </div>
              <p className="por-bel__tekst">{red.text}</p>
            </div>
          ))}
        </div>
      )}
    </>
  );
}

/** Логото на куриера — официалният файл, а без файл името (5.4). */
function LogoNaKurier({ kurier }: { kurier: string }) {
  const adres = logoNaKurier(kurier);

  return adres === null
    ? <span className="por-det__kurier">{kurier}</span>
    : <img className="por-det__logo" src={adres} alt={kurier} />;
}

/**
 * „Платено на куриера“ (Р325): преписано от метода при поръчката, сменя се тук —
 * върната пратка струва повече от изпратената. Влиза в „Анализи → Печалба“.
 */
function PlatenoNaKuriera({ data }: { data: OrderDetail }) {
  const opashka = useQueryClient();
  const zapisano = data.dostavka.courierCost === null ? '' : data.dostavka.courierCost.toFixed(2);
  const [tekst, setTekst] = useState<string | null>(null);
  const stoynost = tekst ?? zapisano;

  const zapis = useMutation({
    mutationFn: (kurier: number | null) => zadayKurier(data.red.id, kurier),
    onSuccess: (nov) => {
      opashka.setQueryData(['porachka', data.red.id], nov);
      setTekst(null);
    },
  });

  const chislo = stoynost.trim() === '' ? null : Number(stoynost.trim().replace(',', '.'));
  const chetimo = chislo === null || (/^\d{1,3}([.,]\d{1,2})?$/.test(stoynost.trim()) && chislo <= 999.99);

  return (
    <>
      <h3 className="detayl__podzaglavie">Платено на куриера</h3>

      <div className="por-deyst">
        <input
          type="text"
          inputMode="decimal"
          className="por-sp__filtar"
          value={stoynost}
          placeholder="не е въведено"
          aria-label="Платено на куриера (€, без ДДС)"
          aria-invalid={!chetimo ? true : undefined}
          onChange={(sabitie) => setTekst(sabitie.target.value)}
        />

        <button
          type="button"
          className="forma__but"
          disabled={zapis.isPending || !chetimo || stoynost.trim() === zapisano}
          onClick={() => zapis.mutate(chislo)}
        >
          Запиши
        </button>
      </div>

      <p className="por-sp__drebno">
        {!chetimo
          ? 'От 0 до 999,99 €, с до две цифри след запетаята.'
          : zapis.error
            ? opishiGreshka(zapis.error)
            : 'Без ДДС. Ако фирмата не е регистрирана по ДДС, пиши сумата с ДДС: толкова ти струва.'}
      </p>
    </>
  );
}
