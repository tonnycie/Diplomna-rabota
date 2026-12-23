import { useEffect, useState } from 'react';

import type { Adres as ZapazenAdres } from '../../api/profil';
import { chetiAdresi } from '../../api/profil';

/**
 * Запазените адреси на влезлия клиент (състояние D на макета).
 *
 * За влязъл човек формата пада до ЕДИН избор: адресът, телефонът и името вече
 * са в профила му от Етап 9. Това е цялата полза от влизането на този екран —
 * а полза, обещана в текста „адресите ти ще се попълнят сами“ и неизпълнена,
 * е по-лоша от необещана.
 *
 * „Друг адрес“ остава винаги: подарък за друг човек е честа поръчка, а форма,
 * която не го допуска, праща клиента да редактира профила си.
 *
 * Адресите се четат ВЕДНЪЖ и се подават нагоре само когато клиентът избере —
 * тихото попълване на формата при зареждане би изтрило вече написаното, ако
 * профилът се зареди секунда по-късно от първата буква.
 */
export function ZapazeniAdresi({
  izbran,
  izberi,
  drugAdres,
}: {
  izbran: string | null;
  izberi: (adres: ZapazenAdres) => void;
  drugAdres: () => void;
}) {
  const [adresi, setAdresi] = useState<ZapazenAdres[] | null>(null);

  useEffect(() => {
    let otkazano = false;

    void (async () => {
      try {
        const spisak = await chetiAdresi();

        if (!otkazano) {
          setAdresi(spisak);
        }
      } catch {
        // Паднало четене на адреси не спира поръчката: формата си остава
        // празна и се попълва на ръка, както при гост.
        if (!otkazano) {
          setAdresi([]);
        }
      }
    })();

    return () => {
      otkazano = true;
    };
  }, []);

  if (adresi === null || adresi.length === 0) {
    return null;
  }

  return (
    <fieldset className="por-opcii por-adresi">
      <legend className="por-legenda">Запазени адреси</legend>

      {adresi.map((adres) => (
        <label className="por-opt" key={adres.id} htmlFor={`por-adres-${adres.id}`}>
          <input
            type="radio"
            name="por-zapazen"
            id={`por-adres-${adres.id}`}
            checked={izbran === adres.id}
            onChange={() => izberi(adres)}
          />

          <span className="por-opt__b">
            <span className="por-opt__t">{adres.label}</span>
            <span className="por-opt__m">
              {adres.recipientName} · {adres.city}, {adres.line1}
              {adres.line2 !== null && adres.line2 !== '' ? `, ${adres.line2}` : ''} ·{' '}
              {adres.phone}
            </span>
          </span>
        </label>
      ))}

      <label className="por-opt" htmlFor="por-adres-drug">
        <input
          type="radio"
          name="por-zapazen"
          id="por-adres-drug"
          checked={izbran === null}
          onChange={drugAdres}
        />

        <span className="por-opt__b">
          <span className="por-opt__t">Друг адрес</span>
          <span className="por-opt__m">Подарък за някого или еднократна доставка.</span>
        </span>
      </label>
    </fieldset>
  );
}
