import { useEffect, useState } from 'react';

import './KopiraneNaVrazkata.css';

const KOLKO_STOI_KOPIRANO = 2000;

interface KopiraneProps {
  adres: string;

  /** Какво пише на бутона, докато не е копирано. */
  nadpis: string;

  /** Името за екранния четец. В списък надписът е еднакъв на всички редове. */
  etiket: string;

  /** Какво чува човекът с екранен четец, щом връзката е копирана. */
  saobshtenie: string;

  onUspeh: () => void;

  /** Клипбордът липсва или отказва. Какво се показва тогава, решава екранът. */
  onOtkaz: () => void;
}

/** Бутон, който копира пълния адрес на файл (Р187). */
export function KopiraneNaVrazkata({
  adres,
  nadpis,
  etiket,
  saobshtenie,
  onUspeh,
  onOtkaz,
}: KopiraneProps) {
  // Кое поред копиране е, за да започнат двете секунди отначало при втори
  // клик. Нула значи, че бутонът е в обичайния си вид.
  const [kopirano, setKopirano] = useState(0);

  useEffect(() => {
    if (kopirano === 0) {
      return;
    }

    const taymer = setTimeout(() => setKopirano(0), KOLKO_STOI_KOPIRANO);

    return () => clearTimeout(taymer);
  }, [kopirano]);

  async function kopiray() {
    try {
      // На страница по http извън localhost `navigator.clipboard` изобщо го
      // няма. Това хвърля и стига до същото място като отказа.
      await navigator.clipboard.writeText(adres);

      setKopirano((predi) => predi + 1);
      onUspeh();
    } catch {
      setKopirano(0);
      onOtkaz();
    }
  }

  return (
    <>
      <button
        type="button"
        className="kopirane__butone"
        aria-label={etiket}
        onClick={() => void kopiray()}
      >
        {/* Двата надписа са един върху друг и по-дългият държи ширината. */}
        <span className="kopirane__nadpisi">
          <span className={kopirano > 0 ? 'kopirane__nadpis--skrit' : undefined}>{nadpis}</span>
          <span className={kopirano > 0 ? undefined : 'kopirane__nadpis--skrit'}>Копирано</span>
        </span>
      </button>

      <span className="sr" role="status">
        {kopirano > 0 ? saobshtenie : ''}
      </span>
    </>
  );
}
