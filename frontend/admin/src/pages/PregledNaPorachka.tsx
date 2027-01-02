import { useEffect, useRef } from 'react';
import { useNavigate } from 'react-router';
import { useQuery } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import { pari, vzemiPorachka } from '../api/porachki';
import { Znak } from './PorachkiPage';

interface PregledNaPorachkaProps {
  id: string;
  onClose: () => void;
}

/**
 * Попъпът „Преглед“ от иконката-око (решение 8): най-важното от поръчката,
 * без да се напуска списъкът — както при WooCommerce.
 *
 * Вика `vzemiPorachka(id)` — втора заявка, защото списъкът нарочно не носи
 * редовете на всяка поръчка. Рисува се само докато е отворен: затворен попъп
 * не държи заявката си.
 */
export function PregledNaPorachka({ id, onClose }: PregledNaPorachkaProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const kam = useNavigate();

  const { data, isPending, error } = useQuery({
    queryKey: ['porachka', id],
    queryFn: () => vzemiPorachka(id),
  });

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  const { klient, dostavka } = data ?? {};

  return (
    // Esc минава през `cancel` → `close`; фокусът влиза в диалога от
    // `showModal`, а връщането му на иконката е работа на списъка.
    <dialog
      ref={dialogRef}
      className="por-pregled"
      aria-label={data ? `Преглед на поръчка ${data.red.number}` : 'Преглед на поръчка'}
      onClose={onClose}
    >
      <header className="por-pregled__glava">
        <h2 className="por-pregled__zaglavie">
          {data ? (
            <>
              Поръчка {data.red.number} <Znak sastoyanie={data.red.status} />
            </>
          ) : (
            'Преглед на поръчка'
          )}
        </h2>

        <button
          type="button"
          className="por-pregled__zatvori"
          aria-label="Затваряне"
          onClick={() => dialogRef.current?.close()}
        >
          ×
        </button>
      </header>

      {error && (
        <p className="por-deyst__problem" role="alert">
          {opishiGreshka(error, 'Поръчката вече я няма.')}
        </p>
      )}

      {isPending && !error && <p className="por-sp__drebno">Зареждане…</p>}

      {data && klient && dostavka && (
        <>
          <div className="por-pregled__koloni">
            <section>
              <h3 className="detayl__podzaglavie">Фактуриране</h3>

              <p className="por-pregled__red">{klient.customerName}</p>
              <p className="por-pregled__red">
                <a href={`mailto:${klient.email}`}>{klient.email}</a>
              </p>
              <p className="por-pregled__red">{klient.phone}</p>
              <p className="por-pregled__red">{data.plashtane.paymentName}</p>

              {/* Фирмените данни — само при поискана фактура. Отделен адрес за
                  фактуриране в домейна НЯМА: не се търси и не се измисля. */}
              {klient.wantsInvoice && (
                <>
                  {klient.companyName !== null && (
                    <p className="por-pregled__red">{klient.companyName}</p>
                  )}
                  {klient.vatNumber !== null && (
                    <p className="por-pregled__red">ЕИК/ДДС: {klient.vatNumber}</p>
                  )}
                  {klient.companyDetails !== null && (
                    <p className="por-pregled__red">{klient.companyDetails}</p>
                  )}
                </>
              )}
            </section>

            <section>
              <h3 className="detayl__podzaglavie">Доставка</h3>

              <p className="por-pregled__red">{dostavka.shippingName}</p>

              {dostavka.officeLabel !== null && (
                <p className="por-pregled__red">{dostavka.officeLabel}</p>
              )}

              {dostavka.street !== null && (
                <p className="por-pregled__red">
                  {dostavka.street}, {dostavka.postalCode} {dostavka.city}
                </p>
              )}

              <p className="por-pregled__red">{klient.phone}</p>

              {dostavka.note !== null && (
                <p className="por-pregled__red">Бележка: {dostavka.note}</p>
              )}
            </section>
          </div>

          <table className="por-det__redove">
            <thead>
              <tr>
                <th>Продукт</th>
                <th className="por-det__dyasno">Брой</th>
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
                    {red.engravingText !== null && (
                      <div className="por-sp__drebno">гравиране: „{red.engravingText}“</div>
                    )}
                  </td>
                  <td className="por-det__dyasno">{red.quantity}</td>
                  <td className="por-det__dyasno">{pari(red.lineTotal)}</td>
                </tr>
              ))}
            </tbody>
          </table>

          <p className="por-pregled__obshto">Общо: {pari(data.sumi.total)}</p>

          <div className="por-pregled__dolu">
            <button
              type="button"
              className="forma__but forma__but--glaven"
              onClick={() => kam(`/porachki/${id}`)}
            >
              Отвори поръчката
            </button>
          </div>
        </>
      )}
    </dialog>
  );
}
