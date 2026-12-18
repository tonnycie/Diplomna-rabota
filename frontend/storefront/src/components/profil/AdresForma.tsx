import { useState, type FormEvent } from 'react';

import { prazenAdres, type AdresVhod } from '../../api/profil';
import { Greshka, Pole, tekstNaGreshka } from './Forma';

/**
 * Формата за адрес — една за нов и за редакция (Етап 9).
 *
 * Фирмените полета се показват само при вдигната отметка, но стойностите им
 * остават в състоянието: клиент, който свали отметката и после я вдигне пак, не
 * бива да намери празни полета. Същото важи и на сървъра — той ги записва
 * независимо от отметката.
 */
export function AdresForma({
  nachalo,
  nadpis,
  zapishi,
  otkazhi,
}: {
  nachalo?: AdresVhod;
  nadpis: string;
  zapishi: (vhodno: AdresVhod) => Promise<void>;
  otkazhi: () => void;
}) {
  const [danni, setDanni] = useState<AdresVhod>(nachalo ?? prazenAdres());
  const [greshka, setGreshka] = useState<string | null>(null);
  const [prashta, setPrashta] = useState(false);

  function smeni<K extends keyof AdresVhod>(pole: K, stoynost: AdresVhod[K]) {
    setDanni((predi) => ({ ...predi, [pole]: stoynost }));
  }

  async function izprati(sabitie: FormEvent) {
    sabitie.preventDefault();

    setGreshka(null);
    setPrashta(true);

    try {
      await zapishi(danni);
    } catch (problem) {
      setGreshka(tekstNaGreshka(problem));
    } finally {
      setPrashta(false);
    }
  }

  return (
    <form className="pf-adres-forma" onSubmit={izprati} noValidate>
      <Greshka tekst={greshka} />

      <Pole
        etiket="Име на адреса"
        stoynost={danni.label}
        promeni={(nova) => smeni('label', nova)}
        zadalzhitelno
        pomosht="За да го познаваш: „Вкъщи“, „Офис“, „При мама“."
      />

      <div className="pf-dve">
        <Pole
          etiket="Получател"
          stoynost={danni.recipientName}
          promeni={(nova) => smeni('recipientName', nova)}
          avtomatichno="name"
          zadalzhitelno
        />

        <Pole
          etiket="Телефон"
          stoynost={danni.phone}
          promeni={(nova) => smeni('phone', nova)}
          vid="tel"
          avtomatichno="tel"
          zadalzhitelno
          pomosht="Куриерът звъни преди доставка."
        />
      </div>

      <div className="pf-dve">
        <Pole
          etiket="Град"
          stoynost={danni.city}
          promeni={(nova) => smeni('city', nova)}
          avtomatichno="address-level2"
          zadalzhitelno
        />

        <Pole
          etiket="Пощенски код"
          stoynost={danni.postalCode}
          promeni={(nova) => smeni('postalCode', nova)}
          avtomatichno="postal-code"
          zadalzhitelno
        />
      </div>

      <Pole
        etiket="Адрес"
        stoynost={danni.line1}
        promeni={(nova) => smeni('line1', nova)}
        avtomatichno="address-line1"
        zadalzhitelno
        pomosht="Улица и номер, или офис на куриер."
      />

      <Pole
        etiket="Вход, етаж, апартамент"
        stoynost={danni.line2 ?? ''}
        promeni={(nova) => smeni('line2', nova === '' ? null : nova)}
        avtomatichno="address-line2"
      />

      <Pole
        etiket="Държава"
        stoynost={danni.country}
        promeni={(nova) => smeni('country', nova)}
        avtomatichno="country-name"
        zadalzhitelno
      />

      <label className="pf-otmetka">
        <input
          type="checkbox"
          checked={danni.isCompany}
          onChange={(sabitie) => smeni('isCompany', sabitie.target.checked)}
        />
        Фактура на фирма
      </label>

      {danni.isCompany ? (
        <fieldset className="pf-firma">
          <legend>Данни за фактурата</legend>

          <Pole
            etiket="Фирма"
            stoynost={danni.companyName ?? ''}
            promeni={(nova) => smeni('companyName', nova === '' ? null : nova)}
            avtomatichno="organization"
            zadalzhitelno
          />

          <div className="pf-dve">
            <Pole
              etiket="ЕИК"
              stoynost={danni.companyRegistrationNumber ?? ''}
              promeni={(nova) =>
                smeni('companyRegistrationNumber', nova === '' ? null : nova)
              }
              zadalzhitelno
            />

            <Pole
              etiket="ДДС номер"
              stoynost={danni.companyVatNumber ?? ''}
              promeni={(nova) => smeni('companyVatNumber', nova === '' ? null : nova)}
              pomosht="Само ако фирмата е регистрирана по ДДС."
            />
          </div>

          <Pole
            etiket="Отговорно лице"
            stoynost={danni.companyResponsiblePerson ?? ''}
            promeni={(nova) =>
              smeni('companyResponsiblePerson', nova === '' ? null : nova)
            }
            zadalzhitelno
          />
        </fieldset>
      ) : null}

      <div className="pf-butoni">
        <button type="submit" className="pf-glaven" disabled={prashta}>
          {prashta ? 'Запазване…' : nadpis}
        </button>

        <button type="button" className="pf-vtoren" onClick={otkazhi} disabled={prashta}>
          Откажи
        </button>
      </div>
    </form>
  );
}
