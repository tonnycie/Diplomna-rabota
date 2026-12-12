import { useState } from 'react';
import { Link } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { imeNaVid, tarsiAtributi } from '../api/atributi';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { vzemiFiltrite, zadaiFiltrite } from '../api/kategorii';
import type { CategoryAttributeBinding, CategoryAttributeItem } from '../api/kategorii';
import './Atributi.css';

interface KategoriyaFiltriProps {
  kategoriyaId: string;
}

/** Колкото сървърът дава наведнъж; повече филтрируеми атрибута от това са малко вероятни. */
const NAY_MNOGO = 100;

/** Над този брой промотирани филтри екранът предупреждава (Р66). */
const MNOGO_PROMOTIRANI = 4;

function kakoVrazki(filtri: CategoryAttributeItem[]): CategoryAttributeBinding[] {
  return filtri.map((filtar) => ({
    attributeId: filtar.attributeId,
    isCollapsed: filtar.isCollapsed,
    isPromoted: filtar.isPromoted,
  }));
}

/**
 * Табът „Филтри“ в екрана на категорията: кои атрибути се показват в лентата
 * отстрани и в какъв ред.
 *
 * Всяко действие записва веднага, както сериите на марка и стойностите на
 * атрибут. Няма втори бутон „Запази“: той би значел две различни „запазени“
 * състояния на един екран, а и смяната на таб размонтира съдържанието — тоест
 * несъхранената подредба би изчезнала, без да каже.
 *
 * Праща се целият списък, не разместване: частичната промяна оставя подредба,
 * която зависи от реда, в който заявките са стигнали.
 */
export function KategoriyaFiltri({ kategoriyaId }: KategoriyaFiltriProps) {
  const kesh = useQueryClient();

  const [problem, setProblem] = useState<string | null>(null);
  const [zaDobavyane, setZaDobavyane] = useState('');

  const filtri = useQuery({
    queryKey: ['kategoriya-filtri', kategoriyaId],
    queryFn: () => vzemiFiltrite(kategoriyaId),
  });

  // Само филтрируемите и само активните: сървърът отказва атрибут без
  // отметка „филтър“ с „attribute.not_filterable“, а скритият не се показва.
  const izbor = useQuery({
    queryKey: ['atributi-za-filtri'],
    queryFn: () =>
      tarsiAtributi({
        search: '',
        kind: '',
        groupId: '',
        isVariantAxis: '',
        isFilterable: 'true',
        isActive: 'true',
        sort: 'name',
        desc: false,
        page: 1,
        pageSize: NAY_MNOGO,
      }),
  });

  const zapis = useMutation({
    mutationFn: (vrazki: CategoryAttributeBinding[]) => zadaiFiltrite(kategoriyaId, vrazki),
    onSuccess: async () => {
      setProblem(null);
      setZaDobavyane('');

      await kesh.invalidateQueries({ queryKey: ['kategoriya-filtri', kategoriyaId] });
    },
    onError: (greshka) => {
      const poPoleta = greshkiPoPoleta(greshka);
      const parva = Object.values(poPoleta)[0];

      setProblem(parva ?? opishiGreshka(greshka, 'Категорията я няма — някой я е изтрил.'));
    },
  });

  if (filtri.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  if (filtri.error || !filtri.data) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        {opishiGreshka(filtri.error, 'Филтрите не се заредиха.')}
      </p>
    );
  }

  const danni = filtri.data;
  const nasledeni = danni.inheritedFromCategoryId !== null;
  const redove = danni.attributes;

  const vrazki = kakoVrazki(redove);
  const promotirani = redove.filter((filtar) => filtar.isPromoted).length;
  const vzeti = new Set(redove.map((filtar) => filtar.attributeId));

  const svobodni = (izbor.data?.items ?? []).filter((atribut) => !vzeti.has(atribut.id));
  const neVlezli = (izbor.data?.total ?? 0) - (izbor.data?.items.length ?? 0);

  function premesti(nomer: number, posoka: -1 | 1) {
    const novi = [...vrazki];
    const cel = nomer + posoka;
    const tazi = novi[nomer];
    const drugata = novi[cel];

    if (!tazi || !drugata) {
      return;
    }

    novi[nomer] = drugata;
    novi[cel] = tazi;

    zapis.mutate(novi);
  }

  function dobavi() {
    if (!zaDobavyane) {
      return;
    }

    // Новият влиза последен и отворен: първите два в макета стоят отворени,
    // но кой да е вторият е решение на редактора, не на реда на добавяне.
    zapis.mutate([
      ...vrazki,
      { attributeId: zaDobavyane, isCollapsed: false, isPromoted: false },
    ]);
  }

  function mahni(atributId: string) {
    zapis.mutate(vrazki.filter((vrazka) => vrazka.attributeId !== atributId));
  }

  function obarniSvitostta(atributId: string) {
    zapis.mutate(
      vrazki.map((vrazka) =>
        vrazka.attributeId === atributId
          ? { ...vrazka, isCollapsed: !vrazka.isCollapsed }
          : vrazka,
      ),
    );
  }

  /**
   * „Промотиран“ (Р66): филтърът се показва НАД решетката, преди страничната
   * лента. Различно нещо от „свит“ — свитият стои в лентата, но затворен.
   */
  function obarniPromoviraneto(atributId: string) {
    zapis.mutate(
      vrazki.map((vrazka) =>
        vrazka.attributeId === atributId
          ? { ...vrazka, isPromoted: !vrazka.isPromoted }
          : vrazka,
      ),
    );
  }

  return (
    <>
      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      {nasledeni && (
        <div className="kat-filtri__nasledeni">
          <p>
            Тези филтри са на „{danni.inheritedFromName}“ и се четат оттам. Категорията
            няма свои — докато е така, промяна в родителя стига и дотук.
          </p>

          <button
            type="button"
            className="forma__but"
            disabled={zapis.isPending || redove.length === 0}
            onClick={() => zapis.mutate(vrazki)}
          >
            Направи ги свои
          </button>
        </div>
      )}

      {/* Промотираните филтри заемат първия екран, а Contentsquare мери, че
          средният посетител вижда около половината страница (50,5% на
          десктоп). Предупреждение, не забрана: редакторът знае категорията
          си по-добре от правилото. */}
      {promotirani > MNOGO_PROMOTIRANI && (
        <p className="forma__podskazka" role="status">
          {promotirani} промотирани филтъра. Те стоят над решетката и изместват
          първия ред продукти надолу — два до четири са достатъчни.
        </p>
      )}

      {redove.length === 0 ? (
        <p className="forma__podskazka">
          Няма филтри — нито свои, нито по пътя нагоре. Лентата отстрани ще е празна и
          решетката ще се подрежда само по цена и новост.
        </p>
      ) : (
        <ul className="taks-forma__spisak">
          {redove.map((filtar, nomer) => (
            <li key={filtar.attributeId} className="taks-forma__red">
              <span className="taks-forma__red-ime">{filtar.name}</span>

              <span className="atr-rolya">
                <span className="atr-znak">{imeNaVid(filtar.inputKind)}</span>

                {filtar.isVariantAxis && <span className="atr-znak atr-znak--os">ос</span>}

                {filtar.valueCount > 0 && (
                  <span className="taks-forma__red-adres">
                    {filtar.valueCount} стойности
                  </span>
                )}

                {!filtar.isActive && (
                  <span className="taks-forma__red-adres" style={{ color: 'var(--error)' }}>
                    скрит
                  </span>
                )}
              </span>

              {!nasledeni && (
                <span className="taks-forma__red-butoni">
                  <label className="taks-forma__kutiyka">
                    <input
                      type="checkbox"
                      checked={filtar.isCollapsed}
                      disabled={zapis.isPending}
                      onChange={() => obarniSvitostta(filtar.attributeId)}
                    />
                    свит
                  </label>

                  <label className="taks-forma__kutiyka">
                    <input
                      type="checkbox"
                      checked={filtar.isPromoted}
                      disabled={zapis.isPending}
                      onChange={() => obarniPromoviraneto(filtar.attributeId)}
                    />
                    промотиран
                  </label>

                  <button
                    type="button"
                    className="forma__but forma__but--tih"
                    disabled={nomer === 0 || zapis.isPending}
                    aria-label={`Премести „${filtar.name}“ по-нагоре`}
                    onClick={() => premesti(nomer, -1)}
                  >
                    ↑
                  </button>

                  <button
                    type="button"
                    className="forma__but forma__but--tih"
                    disabled={nomer === redove.length - 1 || zapis.isPending}
                    aria-label={`Премести „${filtar.name}“ по-надолу`}
                    onClick={() => premesti(nomer, 1)}
                  >
                    ↓
                  </button>

                  <button
                    type="button"
                    className="forma__but forma__but--tih"
                    disabled={zapis.isPending}
                    onClick={() => mahni(filtar.attributeId)}
                  >
                    Махни
                  </button>
                </span>
              )}
            </li>
          ))}
        </ul>
      )}

      {!nasledeni && (
        <>
          <div className="kat-filtri__dobavyane">
            <select
              className="forma__vhod"
              value={zaDobavyane}
              aria-label="Атрибут за добавяне"
              disabled={svobodni.length === 0 || zapis.isPending}
              onChange={(event) => setZaDobavyane(event.target.value)}
            >
              <option value="">
                {svobodni.length === 0 ? '— няма други филтрируеми —' : '— избери атрибут —'}
              </option>

              {svobodni.map((atribut) => (
                <option key={atribut.id} value={atribut.id}>
                  {atribut.name}
                </option>
              ))}
            </select>

            <button
              type="button"
              className="forma__but"
              disabled={!zaDobavyane || zapis.isPending}
              onClick={dobavi}
            >
              Добави
            </button>
          </div>

          {redove.length > 0 && (
            <button
              type="button"
              className="forma__but forma__but--tih"
              disabled={zapis.isPending}
              onClick={() => zapis.mutate([])}
            >
              Махни всички и наследявай
            </button>
          )}
        </>
      )}

      <p className="forma__podskazka">
        В списъка влизат само атрибутите с отметка „филтър“ и то активните —
        отметката е разрешението, този екран е мястото. Липсва ли някой, отметни го{' '}
        <Link to="/atributi" className="tabl__vrazka">
          в атрибутите
        </Link>
        .{neVlezli > 0 && ` Показани са първите ${NAY_MNOGO} от ${izbor.data?.total}.`}
      </p>

      <p className="forma__podskazka">
        Първите два филтъра стоят отворени на витрината, останалите — свити, иначе
        лентата става по-висока от решетката с продукти. Отметката „свит“ казва кои.
      </p>
    </>
  );
}
