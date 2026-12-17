import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import {
  imeNaRolya,
  PREPORACHANI_ROLI,
  ROLI_NA_SNIMKA,
  vzemiGaleriyata,
  zadaiGaleriyata,
} from '../api/produkt-sadarzhanie';
import type { ProductImage, ProductImageInput } from '../api/produkt-sadarzhanie';
import { IzborNaSnimka } from '../components/IzborNaSnimka';
import { razmeni } from '../podredba';

interface ProduktGaleriyaProps {
  produktId: string;
  mozheDaPishe: boolean;
}

function kakoVhod(snimki: ProductImage[]): ProductImageInput[] {
  return snimki.map((snimka) => ({
    id: snimka.id,
    mediaAssetId: snimka.mediaAssetId,
    role: snimka.role,
    altText: snimka.altText,
  }));
}

/**
 * Табът „Галерия“.
 *
 * Записва веднага при всяко действие — добавяне, махане, преместване, роля —
 * както филтрите на категория и стойностите на атрибут. Смяната на таб
 * размонтира съдържанието, значи списък с отделен бутон „Запази“ би изчезвал,
 * без да каже. Alt текстът е изключението: той се записва при напускане на
 * полето, защото иначе всяка буква би била заявка.
 *
 * Преместването е с два бутона, не с влачене. WCAG 2.5.7 иска всяко действие
 * с влачене да има и вариант с едно натискане; шест реда не струват двата
 * начина, затова остава онзи, който работи и с клавиатура.
 */
export function ProduktGaleriya({ produktId, mozheDaPishe }: ProduktGaleriyaProps) {
  const kesh = useQueryClient();

  const [redove, setRedove] = useState<ProductImage[]>([]);
  const [problem, setProblem] = useState<string | null>(null);
  const [izborOtvoren, setIzborOtvoren] = useState(false);

  const galeriya = useQuery({
    queryKey: ['produkt-galeriya', produktId],
    queryFn: () => vzemiGaleriyata(produktId),
  });

  useEffect(() => {
    if (galeriya.data) {
      setRedove(galeriya.data);
    }
  }, [galeriya.data]);

  const zapis = useMutation({
    mutationFn: (vhod: ProductImageInput[]) => zadaiGaleriyata(produktId, vhod),
    onSuccess: async (rezultat) => {
      setProblem(null);
      setRedove(rezultat);

      // Продуктът носи липсите за публикуване и главната снимка: и двете се
      // менят от този таб.
      await kesh.invalidateQueries({ queryKey: ['produkt', produktId] });
      await kesh.invalidateQueries({ queryKey: ['produkti'] });
    },
    onError: (greshka) => {
      setProblem(opishiGreshka(greshka, 'Продуктът го няма — някой го е изтрил междувременно.'));

      // Отказът оставя сървъра непроменен, затова екранът се връща към
      // неговото състояние: инак редът изглежда махнат, а не е.
      void galeriya.refetch();
    },
  });

  function zapishi(novi: ProductImage[]) {
    setRedove(novi);
    zapis.mutate(kakoVhod(novi));
  }

  function dobavi(idta: string[]) {
    const veche = new Set(redove.map((snimka) => snimka.mediaAssetId));
    const novi = idta.filter((id) => !veche.has(id));

    if (novi.length === 0) {
      return;
    }

    // Първата снимка на празна галерия става главната: тя отива в решетката
    // на каталога и в резултатите на търсачката, а галерия без главна не се
    // публикува.
    const imaGlavna = redove.some((snimka) => snimka.role === 'Main');

    const dobaveni: ProductImage[] = novi.map((mediaAssetId, nomer) => ({
      id: '',
      mediaAssetId,
      sortOrder: redove.length + nomer,
      role: !imaGlavna && nomer === 0 ? 'Main' : null,
      altText: null,
      libraryAltText: null,
      url: `/media/${mediaAssetId}`,
      thumbUrl: `/media/${mediaAssetId}/thumb`,
      width: 0,
      height: 0,
      variantIds: [],
    }));

    zapishi([...redove, ...dobaveni]);
  }

  function premesti(nomer: number, posoka: -1 | 1) {
    const kam = nomer + posoka;

    if (kam < 0 || kam >= redove.length) {
      return;
    }

    zapishi(razmeni(redove, nomer, kam));
  }

  function mahni(nomer: number) {
    zapishi(redove.filter((_, nomerNaReda) => nomerNaReda !== nomer));
  }

  function smeniRolya(nomer: number, rolya: string) {
    const novi = redove.map((snimka, nomerNaReda) => {
      if (nomerNaReda === nomer) {
        return { ...snimka, role: rolya === '' ? null : rolya };
      }

      // Главната е една: избирането на нова маха предишната. Инак „главната“
      // зависи от това кой ред е прочетен пръв, а сървърът отказва две.
      if (rolya === 'Main' && snimka.role === 'Main') {
        return { ...snimka, role: null };
      }

      return snimka;
    });

    zapishi(novi);
  }

  function smeniAlt(nomer: number, tekst: string) {
    setRedove((predishni) =>
      predishni.map((snimka, nomerNaReda) =>
        nomerNaReda === nomer ? { ...snimka, altText: tekst } : snimka,
      ),
    );
  }

  if (galeriya.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  if (galeriya.error) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        {opishiGreshka(galeriya.error, 'Галерията не се зареди.')}
      </p>
    );
  }

  const nalichniRoli = new Set(redove.map((snimka) => snimka.role).filter(Boolean) as string[]);
  const lipsvashti = PREPORACHANI_ROLI.filter((rolya) => !nalichniRoli.has(rolya));

  return (
    <div className="prod-galeriya">
      <p className="forma__podskazka">
        Промените в този раздел се записват веднага. Редът тук е редът в
        галерията на страницата.
      </p>

      {/* Броячът закрива дълг 13 от Етап 5. Остава ПРЕПОРЪКА, не условие:
          публикуването иска една снимка (Р42), а шестте са число от
          проучването — 42% от участниците преценяват размера от снимките, но
          и една вярна снимка е по-добра от шест случайни. Затова екранът
          брои и назовава липсващото, без да спира работата. */}
      {redove.length > 0 && (
        <p
          className={
            redove.length < PREPORACHANI_ROLI.length
              ? 'prod-galeriya__broy prod-galeriya__broy--malko'
              : 'prod-galeriya__broy'
          }
          role="status"
        >
          {redove.length} от {PREPORACHANI_ROLI.length} препоръчани снимки
        </p>
      )}

      {problem && <p className="forma__greshka">{problem}</p>}

      {redove.length === 0 && (
        <p className="prod-prazno">
          Няма снимки. Проучването иска поне шест: обща, мащабна референция,
          текстура, в ръка, кутия и детайл.
        </p>
      )}

      {redove.length > 0 && (
        <ul className="prod-galeriya__spisak">
          {redove.map((snimka, nomer) => (
            <li className="prod-galeriya__red" key={snimka.id || snimka.mediaAssetId}>
              <img
                className="prod-galeriya__snimka"
                src={snimka.thumbUrl ?? snimka.url}
                alt=""
                width={64}
                height={64}
                loading="lazy"
              />

              <div className="prod-galeriya__polya">
                <label className="prod-galeriya__pole">
                  <span className="forma__etiket">Роля</span>

                  <select
                    className="forma__vhod"
                    value={snimka.role ?? ''}
                    disabled={!mozheDaPishe}
                    onChange={(event) => smeniRolya(nomer, event.target.value)}
                  >
                    <option value="">без роля</option>
                    {ROLI_NA_SNIMKA.map((rolya) => (
                      <option key={rolya.kod} value={rolya.kod}>
                        {rolya.etiket}
                      </option>
                    ))}
                  </select>
                </label>

                <label className="prod-galeriya__pole prod-galeriya__pole--shiroko">
                  <span className="forma__etiket">Alt текст за този продукт</span>

                  <input
                    className="forma__vhod"
                    type="text"
                    value={snimka.altText ?? ''}
                    maxLength={300}
                    disabled={!mozheDaPishe}
                    placeholder={snimka.libraryAltText ?? 'Какво се вижда на снимката'}
                    onChange={(event) => smeniAlt(nomer, event.target.value)}
                    onBlur={() => zapis.mutate(kakoVhod(redove))}
                  />
                </label>
              </div>

              <div className="prod-galeriya__butoni">
                <button
                  type="button"
                  className="forma__but"
                  disabled={!mozheDaPishe || nomer === 0}
                  aria-label={`Премести ${nomer + 1} нагоре`}
                  onClick={() => premesti(nomer, -1)}
                >
                  ↑
                </button>

                <button
                  type="button"
                  className="forma__but"
                  disabled={!mozheDaPishe || nomer === redove.length - 1}
                  aria-label={`Премести ${nomer + 1} надолу`}
                  onClick={() => premesti(nomer, 1)}
                >
                  ↓
                </button>

                <button
                  type="button"
                  className="forma__but forma__but--tih"
                  disabled={!mozheDaPishe}
                  onClick={() => mahni(nomer)}
                >
                  Махни
                </button>
              </div>

              {snimka.variantIds.length > 0 && (
                <p className="prod-galeriya__belezhka">
                  Показва се при {snimka.variantIds.length}{' '}
                  {snimka.variantIds.length === 1 ? 'вариант' : 'варианта'}. Докато
                  е така, не може да се махне.
                </p>
              )}
            </li>
          ))}
        </ul>
      )}

      {lipsvashti.length > 0 && redove.length > 0 && (
        <p className="forma__podskazka">
          Липсват роли: {lipsvashti.map((rolya) => imeNaRolya(rolya)).join(', ')}.
          Проучването назовава четирите по предназначение, защото галерия от шест
          случайни снимки не отговаря на въпросите, които купувачът задава.
        </p>
      )}

      {mozheDaPishe && (
        <div className="prod-galeriya__dolu">
          <button
            type="button"
            className="forma__but forma__but--glaven"
            onClick={() => setIzborOtvoren(true)}
          >
            Добави снимки
          </button>

          {zapis.isPending && <span className="forma__znak">Записване…</span>}
        </div>
      )}

      <IzborNaSnimka
        otvoren={izborOtvoren}
        izbrano={null}
        mnozhestven
        onIzborNaNyakolko={dobavi}
        onIzbor={(id) => {
          if (id) {
            dobavi([id]);
          }
        }}
        onZatvori={() => setIzborOtvoren(false)}
      />
    </div>
  );
}
