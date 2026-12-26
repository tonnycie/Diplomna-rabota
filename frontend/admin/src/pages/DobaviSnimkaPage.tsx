import { useEffect, useId, useRef, useState } from 'react';
import { Link } from 'react-router';

import { eDokument, PRIETI_FORMATI, PRIETI_TIPOVE, razmerPaleno, TAVAN_BAYTOVE } from '../api/media';
import type { MediaDetail } from '../api/media';
import { useKachvane } from '../components/KachvaneProvider';
import type { Kachvane } from '../components/KachvaneProvider';
import { kamFayl } from '../vitrina';
import './DobaviSnimkaPage.css';

const KOLKO_STOI_KOPIRANO = 2000;

/**
 * Качване на снимки и копиране на връзката към тях (Р185–Р187). Самата опашка
 * е в `KachvaneProvider`; тук е само как изглежда.
 */
export function DobaviSnimkaPage() {
  const { spisak, dobavi, izchisti } = useKachvane();
  const redove = spisak('dobavi');

  const [vlachi, setVlachi] = useState(false);
  const poleZaFayl = useRef<HTMLInputElement>(null);

  // dragleave пристига и когато показалецът мине от правоъгълника върху
  // надписа или бутона в него. Без брояч рамката мига.
  const dalbochina = useRef(0);

  // Файл, пуснат до правоъгълника, не прави нищо. Без това браузърът го отваря
  // в нов раздел. Правоъгълникът обработва своите събития преди прозореца и ги
  // отбелязва с preventDefault, затова тук стигат само чуждите.
  useEffect(() => {
    function spri(event: DragEvent) {
      if (event.defaultPrevented || !event.dataTransfer || !nosiFaylove(event.dataTransfer)) {
        return;
      }

      event.preventDefault();
      event.dataTransfer.dropEffect = 'none';
    }

    window.addEventListener('dragover', spri);
    window.addEventListener('drop', spri);

    return () => {
      window.removeEventListener('dragover', spri);
      window.removeEventListener('drop', spri);
    };
  }, []);

  const kachvaSe = redove.some(
    (red) => red.sastoyanie === 'chaka' || red.sastoyanie === 'kachva');

  return (
    <div className="dobavi-snimka">
      <h1 className="dobavi-snimka__zaglavie">Добави снимка</h1>

      <div
        className={`dobavi-snimka__zona${vlachi ? ' dobavi-snimka__zona--vlachi' : ''}`}
        onDragEnter={(event) => {
          if (!nosiFaylove(event.dataTransfer)) {
            return;
          }

          event.preventDefault();
          dalbochina.current += 1;
          setVlachi(true);
        }}
        onDragOver={(event) => {
          // Без това drop изобщо не се случва.
          if (nosiFaylove(event.dataTransfer)) {
            event.preventDefault();
          }
        }}
        onDragLeave={() => {
          dalbochina.current -= 1;

          if (dalbochina.current <= 0) {
            dalbochina.current = 0;
            setVlachi(false);
          }
        }}
        onDrop={(event) => {
          if (!nosiFaylove(event.dataTransfer)) {
            return;
          }

          event.preventDefault();
          dalbochina.current = 0;
          setVlachi(false);

          const { faylove, papki } = kakvoEPusnato(event.dataTransfer);
          dobavi('dobavi', faylove, papki);
        }}
      >
        <p className="dobavi-snimka__pokana">Преместете файла тук</p>
        <p className="dobavi-snimka__ili">или</p>

        <button
          type="button"
          className="dobavi-snimka__butone"
          aria-describedby="dobavi-snimka-formati"
          onClick={() => poleZaFayl.current?.click()}
        >
          Избор на файлове
        </button>

        {/* `hidden`, а не само невидимо: иначе Tab спира на поле, което не се
            вижда. Бутонът го отваря и така. */}
        <input
          ref={poleZaFayl}
          type="file"
          multiple
          hidden
          accept={PRIETI_TIPOVE}
          onChange={(event) => {
            dobavi('dobavi', Array.from(event.target.files ?? []));

            // Полето се изчиства, иначе изборът на същия файл втори път не
            // задейства onChange — стойността не се е променила.
            event.target.value = '';
          }}
        />
      </div>

      {/* `/media/{id}` се отваря без вход, а PDF с товарителница или фактура
          изглежда като подходящ за това място (Р182). */}
      <p id="dobavi-snimka-formati" className="dobavi-snimka__belezhka">
        {PRIETI_FORMATI}, до {razmerPaleno(TAVAN_BAYTOVE)}. Файловете са публични: не качвай
        документи с данни на клиенти.
      </p>

      {redove.length > 0 && (
        <ul className="dobavi-snimka__spisak">
          {redove.map((red) => (
            <RedNaFayl key={red.id} red={red} />
          ))}
        </ul>
      )}

      {redove.length > 0 && !kachvaSe && (
        <button
          type="button"
          className="dobavi-snimka__izchisti"
          onClick={() => izchisti('dobavi')}
        >
          Изчисти списъка
        </button>
      )}

      {/* За екранния четец: по един ред за края на всеки файл. Стои отделно от
          списъка, защото там се сменят и процентите, а те не се четат. */}
      <div className="sr" role="log">
        {redove
          .filter((red) => red.media || red.greshka)
          .map((red) => (
            <p key={red.id}>
              {red.ime}: {tekstNaSastoyanieto(red)}
            </p>
          ))}
      </div>
    </div>
  );
}

function RedNaFayl({ red }: { red: Kachvane }) {
  // Кой пореден отказ на клипборда е. Числото е и ключ на полето: при втори
  // отказ то се появява наново и пак взема фокуса.
  const [otkazi, setOtkazi] = useState(0);

  const adres = red.media && kamFayl(red.media.url);

  return (
    <li className="dobavi-snimka__red">
      <span className="dobavi-snimka__kadar">
        {red.media && <Miniatyura fayl={red.media} />}
      </span>

      <div className="dobavi-snimka__danni">
        <p className="dobavi-snimka__ime" title={red.ime}>
          {red.ime}
        </p>

        {red.sastoyanie === 'kachva' && (
          <div
            className="dobavi-snimka__lenta"
            role="progressbar"
            aria-label={`Качване на ${red.ime}`}
            // Без стойност, докато сървърът работи: колко остава, не се знае.
            aria-valuenow={red.procent < 100 ? red.procent : undefined}
            aria-valuemin={0}
            aria-valuemax={100}
          >
            <div className="dobavi-snimka__pulnezh" style={{ width: `${red.procent}%` }} />
          </div>
        )}

        <p className={`dobavi-snimka__sastoyanie dobavi-snimka__sastoyanie--${red.sastoyanie}`}>
          {tekstNaSastoyanieto(red)}
        </p>
      </div>

      {red.media && adres && (
        <div className="dobavi-snimka__butoni">
          <Link
            className="dobavi-snimka__butone"
            to={`/mediya/${red.media.id}`}
            aria-label={`Редактиране на ${red.ime}`}
          >
            Редактиране
          </Link>

          <KopiraneNaVrazkata
            ime={red.ime}
            adres={adres}
            onUspeh={() => setOtkazi(0)}
            onOtkaz={() => setOtkazi((predi) => predi + 1)}
          />
        </div>
      )}

      {adres && otkazi > 0 && <VrazkaZaRakata key={otkazi} ime={red.ime} adres={adres} />}
    </li>
  );
}

/**
 * Версията `thumb`, а не локалният файл: повечето браузъри не рисуват HEIC.
 * Влаченето ѝ е спряно: снимка от страницата се влачи като файл и
 * правоъгълникът би качил миниатюрата.
 */
function Miniatyura({ fayl }: { fayl: MediaDetail }) {
  if (eDokument(fayl)) {
    return <>PDF</>;
  }

  const thumb = fayl.renditions.find((versiya) => versiya.variant === 'thumb');

  return <img src={thumb?.url ?? fayl.url} alt="" draggable={false} decoding="async" />;
}

interface KopiraneProps {
  ime: string;
  adres: string;
  onUspeh: () => void;
  onOtkaz: () => void;
}

function KopiraneNaVrazkata({ ime, adres, onUspeh, onOtkaz }: KopiraneProps) {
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
        className="dobavi-snimka__butone"
        aria-label={`Копиране на връзката към ${ime}`}
        onClick={() => void kopiray()}
      >
        {/* Двата надписа са един върху друг и по-дългият държи ширината. */}
        <span className="dobavi-snimka__nadpisi">
          <span className={kopirano > 0 ? 'dobavi-snimka__nadpis--skrit' : undefined}>
            Копиране на връзката
          </span>
          <span className={kopirano > 0 ? undefined : 'dobavi-snimka__nadpis--skrit'}>
            Копирано
          </span>
        </span>
      </button>

      <span className="sr" role="status">
        {kopirano > 0 ? `Връзката към ${ime} е копирана.` : ''}
      </span>
    </>
  );
}

/** Резервният път, когато клипбордът липсва или откаже. */
function VrazkaZaRakata({ ime, adres }: { ime: string; adres: string }) {
  const pole = useRef<HTMLInputElement>(null);
  const idNaObyasnenie = useId();

  // Фокусът отива в полето: само така маркираният текст се копира с Ctrl+C.
  useEffect(() => {
    pole.current?.focus();
    pole.current?.select();
  }, []);

  return (
    <div className="dobavi-snimka__rachno">
      <p id={idNaObyasnenie}>Копирането не стана. Копирай връзката оттук.</p>

      <input
        ref={pole}
        className="dobavi-snimka__vrazka"
        readOnly
        value={adres}
        aria-label={`Връзка към ${ime}`}
        aria-describedby={idNaObyasnenie}
      />
    </div>
  );
}

/** Влаченият текст и връзките също са „влачене“, но не са файлове. */
function nosiFaylove(danni: DataTransfer): boolean {
  return danni.types.includes('Files');
}

/**
 * Папката идва като файл без тип и с някакъв размер: по тях не се различава от
 * HEIC. Праща ли се, заявката пада и изглежда като прекъсната връзка.
 */
function kakvoEPusnato(danni: DataTransfer): { faylove: File[]; papki: Set<File> } {
  const faylove: File[] = [];
  const papki = new Set<File>();

  for (const zapis of Array.from(danni.items)) {
    // Снимка, влачена от друга страница, носи и адреса си като текст.
    if (zapis.kind !== 'file') {
      continue;
    }

    const vhod = zapis.webkitGetAsEntry();

    if (vhod?.isDirectory) {
      const papka = new File([], vhod.name);

      papki.add(papka);
      faylove.push(papka);
      continue;
    }

    const file = zapis.getAsFile();

    if (file) {
      faylove.push(file);
    }
  }

  return { faylove, papki };
}

function tekstNaSastoyanieto(red: Kachvane): string {
  switch (red.sastoyanie) {
    case 'chaka':
      return 'На ред';
    case 'kachva':
      return red.procent < 100
        ? `Качени ${red.procent}%, остават ${100 - red.procent}%`
        : 'Обработва се…';
    case 'gotovo':
      return 'Качено';
    case 'veche':
      // Еднаквият файл не се записва втори път (Р16) и в библиотеката е с
      // името от първото качване. Без него човекът търси там своето.
      return red.media && red.media.originalFileName !== red.ime
        ? `Вече е в библиотеката като „${red.media.originalFileName}“`
        : 'Вече е в библиотеката';
    case 'greshka':
      return red.greshka ?? 'Качването не стана.';
  }
}
