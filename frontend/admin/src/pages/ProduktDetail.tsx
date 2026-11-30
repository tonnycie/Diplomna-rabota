import { useState } from 'react';
import { Link, useParams } from 'react-router';

import { DetailPage, DetailRed } from '../components/templates/DetailPage';
import type { DetailHistoryItem, StatusTon } from '../components/templates/DetailPage';
import { namieriProdukt } from '../demo/produkti';

const eur = new Intl.NumberFormat('bg-BG', { style: 'currency', currency: 'EUR' });

const TONOVE: Record<string, StatusTon> = {
  Публикуван: 'uspeh',
  Чернова: 'chakane',
  Скрит: 'neutralen',
};

const ISTORIYA: DetailHistoryItem[] = [
  { id: '1', when: '28.11.2026, 14:12', who: 'Мария Петрова', what: 'Цената е променена от 92,00 € на 86,00 €' },
  { id: '2', when: '24.11.2026, 09:40', who: 'Мария Петрова', what: 'Наличността е обновена на 14 броя' },
  { id: '3', when: '12.11.2026, 16:05', who: 'Администратор', what: 'Продуктът е публикуван' },
  { id: '4', when: '12.11.2026, 15:58', who: 'Администратор', what: 'Продуктът е създаден' },
];

export function ProduktDetail() {
  const { id } = useParams();
  const produkt = namieriProdukt(id);
  const [note, setNote] = useState<string>();

  if (!produkt) {
    return (
      <div className="detayl">
        <h1>Няма такъв продукт</h1>
        <p style={{ color: 'var(--ink2)' }}>
          Продуктът е изтрит или адресът е сгрешен. <Link to="/produkti">Към списъка</Link>
        </p>
      </div>
    );
  }

  return (
    <DetailPage
      backTo="/produkti"
      backLabel="Всички продукти"
      title={produkt.name}
      status={{ label: produkt.status, tone: TONOVE[produkt.status] ?? 'neutralen' }}
      meta={`Код ${produkt.sku} · ${produkt.category} · последна промяна ${produkt.updatedAt}`}
      note={note}
      sections={[
        {
          id: 'opisanie',
          title: 'Описание',
          content: <p>{produkt.description}</p>,
        },
        {
          id: 'ceni',
          title: 'Цени и наличност',
          content: (
            <dl style={{ margin: 0 }}>
              <DetailRed label="Цена">{eur.format(produkt.price)}</DetailRed>
              <DetailRed label="Наличност">
                <span style={{ color: produkt.stock === 0 ? 'var(--error)' : undefined }}>
                  {produkt.stock} броя
                </span>
              </DetailRed>
              <DetailRed label="Категория">{produkt.category}</DetailRed>
            </dl>
          ),
        },
        {
          id: 'seo',
          title: 'SEO',
          content: (
            <dl style={{ margin: 0 }}>
              <DetailRed label="Адрес">/{produkt.slug}</DetailRed>
              <DetailRed label="Meta заглавие">{produkt.name}</DetailRed>
            </dl>
          ),
        },
      ]}
      actions={[
        { label: 'Редактирай', variant: 'glaven', onClick: () => setNote('Редакцията на съществуващ продукт идва в Етап 5.') },
        { label: 'Дублирай', onClick: () => setNote('Дублирането идва в Етап 5.') },
        { label: 'Изтрий', variant: 'opasen', onClick: () => setNote('Изтриването ще иска потвърждение — Етап 5.') },
      ]}
      history={ISTORIYA}
    />
  );
}