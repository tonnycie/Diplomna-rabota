import { useEffect, useRef, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';

import {
  BANDAL_SASTOYANIYA,
  vzemiBandal,
  vzemiBandalite,
  vzemiVsichkiBandali,
  zadaiBandalite,
  zapishiBandal,
} from '../api/bandali';
import type { BundleDetail } from '../api/bandali';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { evro } from '@shared/pari';
import type { ProductDetail } from '../api/produkti';
import {
  BandalForma,
  PRAZEN_BANDAL,
  kamZayavka,
  otBandal,
  proveriBandala,
} from '../components/BandalForma';
import type { BandalStoynosti } from '../components/BandalForma';
import { useZapisVednaga } from '../hooks/useZapisVednaga';
import { razmeni } from '../podredba';

import '../components/templates/FormPage.css';
import './TaksonomiyaForma.css';
import './ProduktChestoKupuvani.css';

interface ProduktChestoKupuvaniProps {
  /** Прочетеният продукт; `null` при нов. */
  product: ProductDetail | null;
  /** Отворен ли е табът: дотогава списъкът не се чете. */
  active: boolean;
  editable: boolean;
}

/**
 * Табът „Често купувани“ (И6–И8, Р220): таблицата на закачените бъндъли,
 * попъпът „Редактирай“, който променя ГЛОБАЛНИЯ бъндъл, и попъпът „Добави
 * бъндъли“ с всички бъндъли наведнъж. Записва се веднага, без свой бутон.
 */
export function ProduktChestoKupuvani({ product, active, editable }: ProduktChestoKupuvaniProps) {
  return product ? (
    <Zakachenite productId={product.id} active={active} editable={editable} />
  ) : (
    <p className="forma__podskazka">Запиши продукта, после закачи бъндъли.</p>
  );
}

interface ZakacheniteProps {
  productId: string;
  active: boolean;
  editable: boolean;
}

function Zakachenite({ productId, active, editable }: ZakacheniteProps) {
  const [redaktiran, setRedaktiran] = useState<string | null>(null);
  const [popapZaDobavyane, setPopapZaDobavyane] = useState(false);
  const dobaviRef = useRef<HTMLButtonElement>(null);

  // Бутонът, отворил попъпа „Редактирай“: фокусът се връща на него изрично
  // (Safari-бележката в търсачката).
  const otvoril = useRef<HTMLButtonElement | null>(null);

  const spisak = useZapisVednaga({
    queryKey: ['produkt-bandali', productId],
    active,
    read: () => vzemiBandalite(productId),
    write: (novi) => zadaiBandalite(productId, novi.map((red) => red.id)),
  });

  // Всички бъндъли се четат чак когато попъпът ги поиска (И8). Хуковете са
  // ПРЕДИ ранното връщане: хук след него се появява при второ рендиране и
  // React пада с „повече хукове от предишния път“.
  const vsichki = useQuery({
    queryKey: ['bandali', 'vsichki'],
    queryFn: vzemiVsichkiBandali,
    enabled: popapZaDobavyane,
  });

  if (!spisak.data) {
    return spisak.error ? (
      <p className="forma__greshka" role="alert">
        {opishiGreshka(spisak.error, 'Продуктът го няма.')}
      </p>
    ) : (
      <p className="forma__podskazka">Зарежда…</p>
    );
  }

  const bandali = spisak.data;

  // По ид, не по номер на реда: докато кликът стигне, списъкът може вече да
  // е друг (същото като при „Свързани продукти“).
  function premesti(koy: string, posoka: -1 | 1) {
    void spisak.zapishi((sega) => {
      const nomer = sega.findIndex((red) => red.id === koy);
      const kam = nomer + posoka;

      return nomer < 0 || kam < 0 || kam >= sega.length ? sega : razmeni(sega, nomer, kam);
    });
  }

  /** „Махни“ разкача от този продукт; бъндълът остава в мениджъра (И8). */
  function mahni(koy: string) {
    void spisak.zapishi((sega) => sega.filter((red) => red.id !== koy));
    dobaviRef.current?.focus();
  }

  function zakachi(koy: string) {
    void spisak.zapishi((sega) => {
      const veche = sega.some((red) => red.id === koy);
      const nov = vsichki.data?.find((red) => red.id === koy);

      return veche || !nov ? sega : [...sega, nov];
    });
  }

  return (
    <div className="pchk">
      {editable && (
        <p className="forma__podskazka">
          Промените в този раздел се записват веднага.
          <span role="status">{spisak.isSaving && ' Записва…'}</span>
        </p>
      )}

      {bandali.length === 0 ? (
        <p className="forma__podskazka">Няма закачени бъндъли.</p>
      ) : (
        <ul className="pchk__spisak">
          {bandali.map((bandal, nomer) => (
            <li key={bandal.id} className="pchk__bandal">
              <div className="pchk__glava">
                <span className="pchk__zaglavie">
                  {bandal.title}
                  {bandal.status === BANDAL_SASTOYANIYA.chernova && (
                    <span className="pchk__chernova"> — Чернова</span>
                  )}
                </span>

                {editable && (
                  <span className="pchk__deystviya">
                    <button
                      type="button"
                      className="forma__but"
                      disabled={nomer === 0}
                      aria-label={`Премести „${bandal.title}“ нагоре`}
                      onClick={() => premesti(bandal.id, -1)}
                    >
                      ↑
                    </button>
                    <button
                      type="button"
                      className="forma__but"
                      disabled={nomer === bandali.length - 1}
                      aria-label={`Премести „${bandal.title}“ надолу`}
                      onClick={() => premesti(bandal.id, 1)}
                    >
                      ↓
                    </button>
                    <button
                      type="button"
                      className="forma__but"
                      onClick={(sabitie) => {
                        otvoril.current = sabitie.currentTarget;
                        setRedaktiran(bandal.id);
                      }}
                    >
                      Редактирай
                    </button>
                    <button
                      type="button"
                      className="forma__but forma__but--tih"
                      aria-label={`Махни „${bandal.title}“`}
                      onClick={() => mahni(bandal.id)}
                    >
                      Махни
                    </button>
                  </span>
                )}
              </div>

              <ProduktiteNaBandala items={bandal.items} />
            </li>
          ))}
        </ul>
      )}

      <Otkaz text={spisak.problem} />

      {editable && (
        <div>
          <button
            ref={dobaviRef}
            type="button"
            className="forma__but"
            aria-haspopup="dialog"
            onClick={() => setPopapZaDobavyane(true)}
          >
            Добави бъндъли
          </button>
        </div>
      )}

      {popapZaDobavyane && (
        <PopapDobaviBandali
          productId={productId}
          zakacheni={bandali.map((red) => red.id)}
          vsichki={vsichki.data}
          greshka={vsichki.error ? 'Списъкът не се зареди. Опитай пак.' : null}
          problem={spisak.problem}
          onPick={zakachi}
          onClose={() => {
            setPopapZaDobavyane(false);
            dobaviRef.current?.focus();
          }}
        />
      )}

      {redaktiran !== null && (
        <PopapRedaktirane
          bandalId={redaktiran}
          productId={productId}
          onClose={() => {
            setRedaktiran(null);
            otvoril.current?.focus();
          }}
        />
      )}
    </div>
  );
}

/**
 * Продуктите на бъндъла, едно под друго (И6): снимка, име, цена, намаление.
 * В попъпа редът е вътре в бутон, а бутонът търпи само phrasing — затова
 * там същото се рисува със `span`, не с `ul`/`li`.
 */
function ProduktiteNaBandala({
  items,
  katoTekst = false,
}: {
  items: BundleDetail['items'];
  katoTekst?: boolean;
}) {
  const Obvivka = katoTekst ? 'span' : 'ul';
  const Red = katoTekst ? 'span' : 'li';

  if (items.length === 0) {
    const Prazno = katoTekst ? 'span' : 'p';

    return <Prazno className="forma__podskazka">Бъндълът е празен.</Prazno>;
  }

  return (
    <Obvivka className="pchk__produkti">
      {items.map((red) => (
        <Red key={red.productId} className="pchk__produkt">
          {red.thumbUrl ? (
            <img className="prod-plochka" src={red.thumbUrl} alt="" width={40} height={40} loading="lazy" />
          ) : (
            <span className="prod-plochka prod-plochka--prazna" aria-hidden="true" />
          )}

          <span className="pchk__ime">{red.name}</span>

          <span className="pchk__ceni">
            <span>{red.regularPrice === null ? '—' : evro(red.regularPrice)}</span>
            <span className="pchk__namalenie">
              {red.discountPercent > 0 ? `−${red.discountPercent} %` : 'без намаление'}
            </span>
          </span>
        </Red>
      ))}
    </Obvivka>
  );
}

function Otkaz({ text }: { text: string | null }) {
  return text ? (
    <p className="forma__greshka" role="alert">
      {text}
    </p>
  ) : null;
}

interface PopapDobaviBandaliProps {
  productId: string;
  zakacheni: readonly string[];
  vsichki: BundleDetail[] | undefined;
  greshka: string | null;
  /** Отказът на последния запис — табът е под попъпа и там не се вижда. */
  problem: string | null;
  onPick: (id: string) => void;
  onClose: () => void;
}

/**
 * „Добави бъндъли“ (И8): всички бъндъли наведнъж, визуализирани както в
 * таблицата. Кликът закача и попъпът остава отворен (Р215); заетият ред пише
 * „Добавено“, а бъндъл, който съдържа този продукт, се вижда, но не се
 * избира — огледалото на сървърния `bundle.contains_product` (Р219).
 */
function PopapDobaviBandali({
  productId,
  zakacheni,
  vsichki,
  greshka,
  problem,
  onPick,
  onClose,
}: PopapDobaviBandaliProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [posleden, setPosleden] = useState<string | null>(null);

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  let sastoyanie: string;

  if (greshka) {
    sastoyanie = greshka;
  } else if (!vsichki) {
    sastoyanie = 'Зарежда…';
  } else if (vsichki.length === 0) {
    sastoyanie = 'Няма бъндъли. Добави първия от „Продукти → Често купувани заедно“.';
  } else {
    sastoyanie = `Бъндъли: ${vsichki.length}`;
  }

  return (
    <dialog
      ref={dialogRef}
      className="pchk-popap"
      aria-label="Добави бъндъли"
      // Само собственото затваряне: React кара и `close` на вложен диалог да
      // бълбука синтетично, а Esc върху търсачката не бива да затваря попъпа.
      onClose={(sabitie) => {
        if (sabitie.target === sabitie.currentTarget) {
          onClose();
        }
      }}
    >
      <div className="pchk-popap__gore">
        <h2 className="pchk-popap__zaglavie">Добави бъндъли</h2>
        <button
          type="button"
          className="forma__but forma__but--tih"
          onClick={() => dialogRef.current?.close()}
        >
          Затвори
        </button>
      </div>

      {vsichki && vsichki.length > 0 && (
        <ul className="pchk-popap__spisak">
          {vsichki.map((bandal) => {
            const dobaven = zakacheni.includes(bandal.id);
            const sadarzhaGo = bandal.items.some((red) => red.productId === productId);
            const zaet = dobaven || sadarzhaGo;

            return (
              <li key={bandal.id}>
                {/* `aria-disabled`, не `disabled`: добавеният ред държи фокуса. */}
                <button
                  type="button"
                  className="pchk-popap__red"
                  aria-disabled={zaet || undefined}
                  onClick={() => {
                    if (!zaet) {
                      setPosleden(bandal.title);
                      onPick(bandal.id);
                    }
                  }}
                >
                  <span className="pchk-popap__red-glava">
                    <span className="pchk__zaglavie">
                      {bandal.title}
                      {bandal.status === BANDAL_SASTOYANIYA.chernova && (
                        <span className="pchk__chernova"> — Чернова</span>
                      )}
                    </span>

                    {dobaven && <span className="pchk-popap__znak">Добавено</span>}
                    {!dobaven && sadarzhaGo && (
                      <span className="pchk-popap__znak">Съдържа този продукт</span>
                    )}
                  </span>

                  <ProduktiteNaBandala items={bandal.items} katoTekst />
                </button>
              </li>
            );
          })}
        </ul>
      )}

      <p className="pchk-popap__sastoyanie" role="status">
        {problem ? <span className="forma__greshka">{problem}</span> : (
          posleden ? `Добавено: „${posleden}“.` : sastoyanie
        )}
      </p>
    </dialog>
  );
}

interface PopapRedaktiraneProps {
  bandalId: string;
  productId: string;
  onClose: () => void;
}

/**
 * „Редактирай“ (И7): променя ГЛОБАЛНИЯ бъндъл, на място, за всички продукти,
 * които го съдържат. Пълни се от `GET /api/bundles/{id}`, не от таба: там
 * списъкът може да е четен преди чужда промяна. Състоянието не се пипа оттук.
 */
function PopapRedaktirane({ bandalId, productId, onClose }: PopapRedaktiraneProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const kesh = useQueryClient();

  const [stoynosti, setStoynosti] = useState<BandalStoynosti>(PRAZEN_BANDAL);
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);
  const [zapisva, setZapisva] = useState(false);

  const zapis = useQuery({
    queryKey: ['bandali', 'edin', bandalId],
    queryFn: () => vzemiBandal(bandalId),
  });

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  useEffect(() => {
    if (zapis.data) {
      setStoynosti(otBandal(zapis.data));
    }
  }, [zapis.data]);

  function postavi(promyana: Partial<BandalStoynosti>) {
    setStoynosti((predishni) => ({ ...predishni, ...promyana }));

    setPoPoleta((predishni) => {
      const novi = { ...predishni };

      for (const klyuch of Object.keys(promyana)) {
        delete novi[klyuch];

        if (klyuch === 'items') {
          for (const stoyashta of Object.keys(novi)) {
            if (stoyashta.startsWith('items[')) {
              delete novi[stoyashta];
            }
          }
        }
      }

      return novi;
    });
  }

  async function zapazi() {
    if (!zapis.data || zapisva) {
      return;
    }

    const greshki = proveriBandala(stoynosti);

    if (zapis.data.status === BANDAL_SASTOYANIYA.publikuvan && stoynosti.items.length === 0) {
      greshki.items = 'Публикуваният бъндъл трябва да има поне един продукт.';
    }

    if (Object.keys(greshki).length > 0) {
      setPoPoleta(greshki);
      return;
    }

    setPoPoleta({});
    setZapisva(true);

    try {
      await zapishiBandal(bandalId, kamZayavka(stoynosti, zapis.data.status));

      // По префикса на ключа (Р220), не точка по точка: бъндълът се вижда в
      // таба на МНОГО продукти, в списъка на мениджъра и в двата попъпа.
      await kesh.invalidateQueries({ queryKey: ['produkt-bandali'] });
      await kesh.invalidateQueries({ queryKey: ['bandali'] });

      dialogRef.current?.close();
    } catch (greshka) {
      setPoPoleta(greshkiPoPoleta(greshka));
      setProblem(opishiGreshka(greshka, 'Бъндълът го няма — някой го е изтрил междувременно.'));
    } finally {
      setZapisva(false);
    }
  }

  return (
    <dialog
      ref={dialogRef}
      className="pchk-popap pchk-popap--forma"
      aria-label="Редактиране на бъндъл"
      // Виж бележката на другия попъп: Esc върху търсачката вътре затваря
      // САМО нея, а React бълбука и нейния `close` дотук.
      onClose={(sabitie) => {
        if (sabitie.target === sabitie.currentTarget) {
          onClose();
        }
      }}
    >
      <div className="pchk-popap__gore">
        <h2 className="pchk-popap__zaglavie">Редактиране на бъндъл</h2>
        <button
          type="button"
          className="forma__but forma__but--tih"
          onClick={() => dialogRef.current?.close()}
        >
          Отказ
        </button>
      </div>

      <p className="forma__podskazka">
        Промяната е по глобалния бъндъл и се отразява на всички продукти, които го съдържат.
      </p>

      {problem && (
        <p className="forma__greshka" role="alert">
          {problem}
        </p>
      )}

      {zapis.isPending ? (
        <p className="forma__podskazka">Зарежда…</p>
      ) : zapis.error ? (
        <p className="forma__greshka" role="alert">
          {opishiGreshka(zapis.error, 'Бъндълът го няма — някой го е изтрил междувременно.')}
        </p>
      ) : (
        <>
          <BandalForma
            stoynosti={stoynosti}
            onPromyana={postavi}
            poPoleta={poPoleta}
            // Самият продукт е зает в търсачката: огледало на втория ред на
            // `bundle.contains_product` (Р219). Сървърният отказ си остава.
            oshteZaeti={[productId]}
          />

          <div className="taks-forma__dialog-butoni">
            <button
              type="button"
              className="forma__but forma__but--tih"
              onClick={() => dialogRef.current?.close()}
            >
              Отказ
            </button>
            <button
              type="button"
              className="forma__but forma__but--glaven"
              disabled={zapisva}
              onClick={() => void zapazi()}
            >
              {zapisva ? 'Записва…' : 'Запази'}
            </button>
          </div>
        </>
      )}
    </dialog>
  );
}
