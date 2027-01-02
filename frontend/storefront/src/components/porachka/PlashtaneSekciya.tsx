import type { PaymentOption } from '../../api/dostavka';
import { IconCheck, IconLock } from '../icons';
import { Pole, Sekciya } from './Pole';
import { vazmozhnoLiE } from './pravila';
import type { Formata, Greshki, Pole as ImeNaPole } from './pravila';

/**
 * Секция 3 — плащане, на СЪЩИЯ екран като доставката (решение 10 на макета).
 *
 * Затова стъпките са три, а не четири: разделянето на две страници добавя
 * зареждане и връщане назад, без да намалява броя полета.
 *
 * **Данни за карта тук НЕ се въвеждат (Р143).** Макетът рисува номер, валидност
 * и CVC, но магазин, който приема номера на карти на собствения си домейн,
 * влиза в целия обхват на PCI DSS. Истинските магазини пращат тези три полета
 * в рамка или страница на доставчика; границата за това е `IPaymentProvider`
 * от Етап 11. Докато зад нея стои симулатор (Р120), полета, които не отиват
 * никъде, са по-лоши от липсващи: карат човека да въведе истинска карта на
 * място, което не я обработва. **Нарочно разминаване с макета.**
 *
 * Несъвместимото плащане не изчезва, а се показва изключено с причина (Р117):
 * изчезнал вариант оставя човека да се чуди дали не е сбъркал нещо.
 */
export function PlashtaneSekciya({
  formata,
  greshki,
  nachini,
  promeni,
  napusna,
  smeniNachin,
  smeniFaktura,
}: {
  formata: Formata;
  greshki: Greshki;
  nachini: PaymentOption[];
  promeni: (pole: ImeNaPole, stoynost: string) => void;
  napusna: (pole: ImeNaPole) => void;
  smeniNachin: (kod: string) => void;
  smeniFaktura: (iska: boolean) => void;
}) {
  return (
    <Sekciya nomer={3} zaglavie="Плащане" belezhka="на същия екран като доставката">
      <fieldset className="por-opcii">
        <legend className="por-legenda">
          Начин на плащане{' '}
          <i className="por-f__zvezda" aria-hidden="true">
            *
          </i>
          <span className="sr"> (задължително)</span>
        </legend>

        {greshki.paymentCode && (
          <p className="por-f__greshka" role="alert">
            {greshki.paymentCode}
          </p>
        )}

        {nachini.map((nachin) => {
          const mozhe = vazmozhnoLiE(
            nachin.incompatibleWith,
            formata.shippingCode,
            nachin.code,
            formata.officeIsAutomat,
          );

          return (
            <label
              className={mozhe ? 'por-opt' : 'por-opt por-opt--spryan'}
              key={nachin.id}
              htmlFor={`por-plasht-${nachin.code}`}
            >
              <input
                type="radio"
                name="por-plashtane"
                id={`por-plasht-${nachin.code}`}
                checked={formata.paymentCode === nachin.code}
                disabled={!mozhe}
                onChange={() => smeniNachin(nachin.code)}
              />

              <span className="por-opt__b">
                <span className="por-opt__t">{nachin.name}</span>

                {nachin.description !== null && nachin.description !== '' && (
                  <span className="por-opt__m">{nachin.description}</span>
                )}

                {!mozhe && (
                  <span className="por-opt__prichina">
                    {nachin.reason
                      ?? (formata.officeIsAutomat
                        ? 'Автоматът не приема пари в брой. Избери друг начин на плащане или офис.'
                        : 'Не върви с избраната доставка.')}
                  </span>
                )}
              </span>

              {/* Надценка няма (Р245): сумата не я съдържа, затова и редът не я
                  показва — „+2.00 €“ до сума без тях беше обещание наопаки (Н9). */}
              <span className="por-opt__p">
                <span className="por-opt__leva">без такса</span>
              </span>
            </label>
          );
        })}
      </fieldset>

      <p className="por-bez-taksi">
        <IconCheck />
        Сумата в резюмето е крайната. Няма такси, които се появяват след този екран.
      </p>

      {formata.paymentCode === 'card' && (
        <p className="por-karta">
          <IconLock />
          Данните на картата се въвеждат на защитената страница на доставчика след
          натискането. Магазинът не ги вижда и не ги пази.
        </p>
      )}

      {/* Фактурата е зад отметка: иска я малцинство, а четирите ѝ полета, оставени
          отворени, вдигат видимите полета от осем на дванайсет (решение 4). */}
      <div className="por-faktura">
        <label className="por-otmetka" htmlFor="por-iska-faktura">
          <input
            type="checkbox"
            id="por-iska-faktura"
            checked={formata.wantsInvoice}
            onChange={(sabitie) => smeniFaktura(sabitie.target.checked)}
          />
          <span>Искам фактура на фирма</span>
        </label>

        {formata.wantsInvoice && (
          <div className="por-faktura__poleta">
            <Pole
              id="por-firma"
              etiket="Име на фирмата"
              zadalzhitelno
              greshka={greshki.companyName}
            >
              {(opisva) => (
                <input
                  className="por-inp"
                  id="por-firma"
                  type="text"
                  autoComplete="organization"
                  value={formata.companyName}
                  aria-describedby={opisva}
                  aria-invalid={greshki.companyName ? true : undefined}
                  onChange={(sabitie) => promeni('companyName', sabitie.target.value)}
                  onBlur={() => napusna('companyName')}
                />
              )}
            </Pole>

            <Pole
              id="por-eik"
              etiket="ЕИК или ДДС номер"
              zadalzhitelno
              greshka={greshki.vatNumber}
            >
              {(opisva) => (
                <input
                  className="por-inp"
                  id="por-eik"
                  type="text"
                  inputMode="numeric"
                  value={formata.vatNumber}
                  aria-describedby={opisva}
                  aria-invalid={greshki.vatNumber ? true : undefined}
                  onChange={(sabitie) => promeni('vatNumber', sabitie.target.value)}
                  onBlur={() => napusna('vatNumber')}
                />
              )}
            </Pole>

            <Pole
              id="por-firma-danni"
              etiket="Адрес на фирмата и МОЛ"
              obyasnenie="По избор — попълва се във фактурата както го напишеш."
            >
              {(opisva) => (
                <textarea
                  className="por-inp"
                  id="por-firma-danni"
                  rows={2}
                  value={formata.companyDetails}
                  aria-describedby={opisva}
                  onChange={(sabitie) => promeni('companyDetails', sabitie.target.value)}
                />
              )}
            </Pole>
          </div>
        )}
      </div>
    </Sekciya>
  );
}
