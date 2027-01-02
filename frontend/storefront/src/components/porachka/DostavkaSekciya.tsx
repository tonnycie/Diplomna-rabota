import type { Office, ShippingOption } from '../../api/dostavka';
import { kogaPristiga } from '../../api/dostavka';
import { evro, leva } from '@shared/pari';
import type { Adres as ZapazenAdres } from '../../api/profil';
import { IzborNaObekt } from './IzborNaObekt';
import { LogoNaKurier } from './LogoNaKurier';
import type { KartovOfis, Kurier } from './kartaNaKuriera';
import { kurieriNaMetoda } from './kartaNaKuriera';
import { ZapazeniAdresi } from './ZapazeniAdresi';
import { Pole, Sekciya } from './Pole';
import type { Formata, Greshki, Pole as ImeNaPole } from './pravila';

/**
 * Секция 2 — доставка: получател, метод, адрес или офис, бележка.
 *
 * Три неща от макета живеят тук:
 *
 * Името е ЕДНО поле (решение 6). Две отделни удвояват работата без да добавят
 * данни — куриерската разписка ги изписва слято.
 *
 * Всеки метод носи КОНКРЕТНА ДАТА (решение 8), не „1–2 работни дни“. Около
 * една пета изоставят заради бавна доставка, а неизвестната доставка се чете
 * като бавна. Това е мястото, където количката съзнателно премълча срока.
 *
 * Безплатното се изписва с ДУМА и със зачертана цена (Р114): „0,00 €“ до реда
 * изглежда като грешка, а зачертаното число казва колко е спестено.
 */
export function DostavkaSekciya({
  formata,
  greshki,
  metodi,
  promeni,
  napusna,
  smeniMetod,
  izberiOfis,
  izberiKurier,
  izberiOtKartata,
  vlyazal,
  izbranAdres,
  izberiAdres,
  drugAdres,
}: {
  formata: Formata;
  greshki: Greshki;
  metodi: ShippingOption[];
  promeni: (pole: ImeNaPole, stoynost: string) => void;
  napusna: (pole: ImeNaPole) => void;
  smeniMetod: (kod: string) => void;
  izberiOfis: (ofis: Office | null) => void;
  izberiKurier: (kurier: Kurier) => void;
  izberiOtKartata: (ofis: KartovOfis | null) => void;
  vlyazal: boolean;
  izbranAdres: string | null;
  izberiAdres: (adres: ZapazenAdres) => void;
  drugAdres: () => void;
}) {
  const izbran = metodi.find((metod) => metod.code === formata.shippingCode) ?? null;

  return (
    <Sekciya nomer={2} zaglavie="Доставка">
      {vlyazal && (
        <ZapazeniAdresi izbran={izbranAdres} izberi={izberiAdres} drugAdres={drugAdres} />
      )}

      <Pole
        id="por-ime"
        etiket="Име и фамилия"
        zadalzhitelno
        greshka={greshki.customerName}
        obyasnenie="Едно поле, не две — така го изписва и куриерската разписка."
      >
        {(opisva) => (
          <input
            className="por-inp"
            id="por-ime"
            type="text"
            autoComplete="name"
            placeholder="Николай Георгиев"
            value={formata.customerName}
            aria-describedby={opisva}
            aria-invalid={greshki.customerName ? true : undefined}
            onChange={(sabitie) => promeni('customerName', sabitie.target.value)}
            onBlur={() => napusna('customerName')}
          />
        )}
      </Pole>

      <fieldset className="por-opcii">
        <legend className="por-legenda">
          Начин на доставка{' '}
          <i className="por-f__zvezda" aria-hidden="true">
            *
          </i>
          <span className="sr"> (задължително)</span>
        </legend>

        {greshki.shippingCode && (
          <p className="por-f__greshka" role="alert">
            {greshki.shippingCode}
          </p>
        )}

        {metodi.map((metod) => (
          <label className="por-opt" key={metod.id} htmlFor={`por-dost-${metod.code}`}>
            <input
              type="radio"
              name="por-dostavka"
              id={`por-dost-${metod.code}`}
              checked={formata.shippingCode === metod.code}
              onChange={() => smeniMetod(metod.code)}
            />

            <span className="por-opt__b">
              <span className="por-opt__t">{metod.name}</span>

              {metod.description !== null && metod.description !== '' && (
                <span className="por-opt__m">{metod.description}</span>
              )}

              <span className="por-opt__srok">
                Получаваш {kogaPristiga(metod.deliveryFrom, metod.deliveryTo)}
              </span>

              {/* Куриерите на метода с офис — още в реда му (5.3). */}
              {metod.requiresOffice && kurieriNaMetoda(metod.carrier).length > 0 && (
                <span className="por-opt__kurieri">
                  {kurieriNaMetoda(metod.carrier).map((kurier) => (
                    <LogoNaKurier key={kurier} kurier={kurier} />
                  ))}
                </span>
              )}
            </span>

            <span className="por-opt__p">
              {metod.free ? (
                <>
                  {/* Зачертаната цена при безплатна доставка: иначе „безплатно“
                      е дума без мярка (Р114). */}
                  {metod.freeBecauseOfThreshold && metod.fullPrice > 0 && (
                    <s className="por-opt__stara">{evro(metod.fullPrice)}</s>
                  )}
                  <span className="por-opt__bezplatno">Безплатна</span>
                </>
              ) : (
                <>
                  <span className="por-opt__cena">{evro(metod.price)}</span>
                  <span className="por-opt__leva">{leva(metod.priceLeva)}</span>

                  {/* Надбавката е вътре в цената и се казва само когато се плаща (Р320). */}
                  {metod.surcharge > 0 && (
                    <span className="por-opt__vkl">
                      вкл. {evro(metod.surcharge)}
                      {metod.surchargeName !== null && <> за „{metod.surchargeName}“</>}
                    </span>
                  )}
                </>
              )}
            </span>
          </label>
        ))}
      </fieldset>

      {izbran?.requiresOffice === true ? (
        <IzborNaObekt
          metod={izbran}
          grad={formata.city}
          kurier={formata.kurier}
          otKartata={formata.ofisOtKartata}
          otSpisaka={formata.courierOfficeId}
          greshka={greshki.courierOfficeId}
          izberiKurier={izberiKurier}
          izberiOtKartata={izberiOtKartata}
          izberiOtSpisaka={izberiOfis}
          smeniGrada={(stoynost) => {
            promeni('city', stoynost);

            // Смяната на града изхвърля избрания от списъка офис: офис в
            // Пловдив при въведена София е по-лошо от липсващ избор, защото
            // изглежда попълнено.
            izberiOfis(null);
          }}
        />
      ) : izbran !== null ? (
        <>
          <Pole id="por-grad" etiket="Град" zadalzhitelno greshka={greshki.city}>
            {(opisva) => (
              <input
                className="por-inp"
                id="por-grad"
                type="text"
                autoComplete="address-level2"
                placeholder="Започни да пишеш…"
                value={formata.city}
                aria-describedby={opisva}
                aria-invalid={greshki.city ? true : undefined}
                onChange={(sabitie) => promeni('city', sabitie.target.value)}
                onBlur={() => napusna('city')}
              />
            )}
          </Pole>

          <Pole
            id="por-ulica"
            etiket="Улица, номер, вход и етаж"
            zadalzhitelno
            greshka={greshki.street}
          >
            {(opisva) => (
              <input
                className="por-inp"
                id="por-ulica"
                type="text"
                autoComplete="street-address"
                placeholder="ул. Христо Г. Данов 12, вх. Б, ет. 3"
                value={formata.street}
                aria-describedby={opisva}
                aria-invalid={greshki.street ? true : undefined}
                onChange={(sabitie) => promeni('street', sabitie.target.value)}
                onBlur={() => napusna('street')}
              />
            )}
          </Pole>

          <Pole
            id="por-kod"
            etiket="Пощенски код"
            obyasnenie="По избор — куриерът го намира по града и улицата."
          >
            {(opisva) => (
              <input
                className="por-inp"
                id="por-kod"
                type="text"
                inputMode="numeric"
                autoComplete="postal-code"
                placeholder="4000"
                value={formata.postalCode}
                aria-describedby={opisva}
                onChange={(sabitie) => promeni('postalCode', sabitie.target.value)}
              />
            )}
          </Pole>
        </>
      ) : null}

      {/* Бележката е сгъната: нужна е на малцина, а разгъната заема мястото на
          полетата, които трябват на всички. */}
      <details className="por-sgaveno">
        <summary>Бележка за куриера или за нас</summary>

        <div className="por-sgaveno__b">
          <label className="por-legenda" htmlFor="por-belezhka">
            Бележка
          </label>

          <textarea
            className="por-inp"
            id="por-belezhka"
            rows={3}
            placeholder="Например: обади се 20 минути преди доставка."
            value={formata.note}
            onChange={(sabitie) => promeni('note', sabitie.target.value)}
          />
        </div>
      </details>
    </Sekciya>
  );
}
