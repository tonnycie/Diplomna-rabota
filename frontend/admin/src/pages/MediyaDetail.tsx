import { useState } from 'react';
import { useNavigate, useParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { kogaPalno } from '../api/audit';
import { greshkiPoPoleta } from '../api/greshki';
import { ApiError } from '../api/client';
import {
  eDokument,
  iztriyFayl,
  razmerPaleno,
  redaktirayFayl,
  vzemiFayl,
} from '../api/media';
import type { MediaChange, MediaDetail } from '../api/media';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { useKachvane } from '../components/KachvaneProvider';
import { DetailPage, DetailRed } from '../components/templates/DetailPage';
import type { DetailAction, DetailSection, StatusTon } from '../components/templates/DetailPage';
import '../components/templates/FormPage.css';
import './MediyaDetail.css';

export function MediyaDetail() {
  const { id = '' } = useParams();
  const kesh = useQueryClient();
  const navigirai = useNavigate();
  const { hasRole } = useAuth();
  const { mahniFayl } = useKachvane();

  // Изтриването иска политика „каталог“, а библиотеката — „медия“. Бутон,
  // който винаги връща 403, е по-лош от липсващ бутон: кара човека да
  // мисли, че нещо се е счупило, вместо че не му е позволено.
  const mozheDaIztriva = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  const [belezhka, setBelezhka] = useState<string | null>(null);
  const [potvarzhdava, setPotvarzhdava] = useState(false);

  const { data, isPending, error } = useQuery({
    queryKey: ['mediya-fayl', id],
    queryFn: () => vzemiFayl(id),
  });

  const zapis = useMutation({
    mutationFn: (promyana: MediaChange) => redaktirayFayl(id, promyana),
    onSuccess: async () => {
      setBelezhka('Промените са записани.');

      await Promise.all([
        kesh.invalidateQueries({ queryKey: ['mediya-fayl', id] }),

        // И решетката остарява: алт текстът и заглавието се виждат в
        // плочките, а баджът „Без алт текст“ трябва да изчезне.
        kesh.invalidateQueries({ queryKey: ['mediya'] }),
      ]);
    },
    onError: (problem: unknown) => setBelezhka(opishiGreshka(problem)),
  });

  const iztrivane = useMutation({
    mutationFn: () => iztriyFayl(id),
    onSuccess: async () => {
      setPotvarzhdava(false);

      // Ид-то е от записа, не от адреса: сървърът приема и друг запис на
      // същото ид, а списъкът с качените пази неговия.
      mahniFayl(data?.id ?? id);

      await kesh.invalidateQueries({ queryKey: ['mediya'] });

      // Записът го няма — няма какво да се показва на този адрес.
      // `replace`, за да не върне бутонът „Назад“ на страница, която ще
      // отговори с 404.
      navigirai('/mediya', { replace: true });
    },
    onError: (problem: unknown) => {
      setPotvarzhdava(false);
      setBelezhka(opishiGreshka(problem));
    },
  });

  if (isPending) {
    return <p style={{ color: 'var(--ink2)' }}>Зареждане…</p>;
  }

  if (error || !data) {
    return (
      <p role="alert" style={{ color: 'var(--error)' }}>
        {opishiGreshka(error)}
      </p>
    );
  }

  const dokument = eDokument(data);

  // Документът няма версии и пиксели (Р183): таблица с един ред и „0×0“ не
  // казват нищо, а изглеждат като грешка.
  const versii: DetailSection[] = dokument
    ? []
    : [{ id: 'versii', title: 'Версии', content: <Versii fayl={data} /> }];

  return (
    <DetailPage
      backTo="/mediya"
      backLabel="Медийна библиотека"
      title={data.title || data.originalFileName}
      status={sastoyanie(data)}
      meta={
        <>
          {!dokument && `${data.width}×${data.height} · `}
          {razmerPaleno(data.sizeBytes)} · {data.contentType} · качен{' '}
          {kogaPalno(data.createdAt)}
        </>
      }
      sections={[
        {
          id: 'pregled',
          title: 'Преглед',
          content: dokument ? <PregledNaDokument fayl={data} /> : <Pregled fayl={data} />,
        },
        {
          id: 'seo',
          title: dokument ? 'Заглавие и описания' : 'Текстове за SEO и достъпност',
          content: (
            <RedakciyaNaTekstove
              // key по ид: при смяна на файла формата се сглобява наново,
              // вместо да задържи стойностите от предишния.
              key={data.id}
              fayl={data}
              zapazva={zapis.isPending}
              greshkiPoPoleta={greshkiPoPoleta(zapis.error)}
              zapishi={(promyana) => {
                setBelezhka(null);
                zapis.mutate(promyana);
              }}
            />
          ),
        },
        ...versii,
        {
          id: 'podrobnosti',
          title: 'Подробности',
          content: (
            <dl style={{ margin: 0 }}>
              <DetailRed label="Име на файла">{data.originalFileName}</DetailRed>
              <DetailRed label="Вид">{dokument ? 'Документ' : data.kind}</DetailRed>
              {!dokument && (
                <DetailRed label="Размери">
                  {data.width}×{data.height} пиксела
                </DetailRed>
              )}
              <DetailRed label="Големина">{razmerPaleno(data.sizeBytes)}</DetailRed>
              <DetailRed label="Последна промяна">
                {data.updatedAt ? kogaPalno(data.updatedAt) : 'няма промени след качването'}
              </DetailRed>
              <DetailRed label="Отпечатък (SHA-256)">
                {/* Целият хеш, не съкратен: по него се разпознава, че два
                    файла са един и същ, и съкратен не служи за нищо. */}
                <code className="mediya-detayl__hesh">{data.sha256}</code>
              </DetailRed>
            </dl>
          ),
        },
      ]}
      note={belezhka ?? undefined}
      actions={deystviya({
        mozheDaIztriva,
        potvarzhdava,
        iztriva: iztrivane.isPending,
        zapochni: () => {
          setBelezhka(null);
          setPotvarzhdava(true);
        },
        otkazhi: () => setPotvarzhdava(false),
        iztriy: () => iztrivane.mutate(),
      })}
    />
  );
}

/**
 * Алт текстът е условие за снимка, не за документ: екранният четец чете самия
 * PDF. „Без алт текст“ там би искало нещо, за което няма поле.
 */
function sastoyanie(fayl: MediaDetail): { label: string; tone: StatusTon } {
  if (eDokument(fayl)) {
    return { label: 'Документ', tone: 'neutralen' };
  }

  return fayl.altText
    ? { label: 'Готов за публикуване', tone: 'uspeh' }
    : { label: 'Без алт текст', tone: 'chakane' };
}

function PregledNaDokument({ fayl }: { fayl: MediaDetail }) {
  return (
    <div className="mediya-detayl__dokument">
      <span className="mediya-detayl__dokument-vid" aria-hidden="true">
        PDF
      </span>

      <a href={fayl.url} target="_blank" rel="noreferrer">
        Отвори документа
      </a>
    </div>
  );
}

function Pregled({ fayl }: { fayl: MediaDetail }) {
  return (
    <div className="mediya-detayl__pregled">
      <a
        className="mediya-detayl__kadar"
        href={fayl.url}
        target="_blank"
        rel="noreferrer"
        title="Отвори оригинала в нов раздел"
      >
        <img
          // Показва се „gallery“, ако я има: оригиналът може да е 10 000
          // пиксела широк и браузърът ще го свие на екрана, но ще изтегли
          // всичките му мегабайти.
          src={adresNaPregleda(fayl)}
          alt={fayl.altText ?? ''}
          loading="eager"
          decoding="async"
        />
      </a>

      <p className="mediya-detayl__pod-kadara">
        Показана е версия за преглед. Щракни, за да видиш оригинала.
      </p>
    </div>
  );
}

function Versii({ fayl }: { fayl: MediaDetail }) {
  return (
    <>
      <table className="mediya-detayl__tablica">
        <thead>
          <tr>
            <th scope="col">Версия</th>
            <th scope="col">Размери</th>
            <th scope="col">Големина</th>
            <th scope="col">Адрес</th>
          </tr>
        </thead>

        <tbody>
          <tr>
            <th scope="row">оригинал</th>
            <td>
              {fayl.width}×{fayl.height}
            </td>
            <td>{razmerPaleno(fayl.sizeBytes)}</td>
            <td>
              <a href={fayl.url} target="_blank" rel="noreferrer">
                {fayl.url}
              </a>
            </td>
          </tr>

          {fayl.renditions.map((versiya) => (
            <tr key={versiya.variant}>
              <th scope="row">{versiya.variant}</th>
              <td>
                {versiya.width}×{versiya.height}
              </td>
              <td>{razmerPaleno(versiya.sizeBytes)}</td>
              <td>
                <a href={versiya.url} target="_blank" rel="noreferrer">
                  {versiya.url}
                </a>
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      <p className="forma__podskazka">
        Версиите се правят при качването и не се променят. По-голяма от оригинала не се
        прави — уголемяването не добавя подробности, а само байтове.
      </p>
    </>
  );
}

interface RedakciyaProps {
  fayl: MediaDetail;
  zapazva: boolean;
  greshkiPoPoleta: Record<string, string>;
  zapishi: (promyana: MediaChange) => void;
}

function RedakciyaNaTekstove({ fayl, zapazva, greshkiPoPoleta, zapishi }: RedakciyaProps) {
  const [altText, setAltText] = useState(fayl.altText ?? '');
  const [title, setTitle] = useState(fayl.title ?? '');
  const [shortDescription, setShortDescription] = useState(fayl.shortDescription ?? '');
  const [longDescription, setLongDescription] = useState(fayl.longDescription ?? '');

  const dokument = eDokument(fayl);

  function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();

    zapishi({
      // Празното поле значи „без стойност“, не низ от нула знака.
      altText: altText.trim() || null,
      title: title.trim() || null,
      shortDescription: shortDescription.trim() || null,
      longDescription: longDescription.trim() || null,
    });
  }

  return (
    <form className="forma" onSubmit={onSubmit}>
      {!dokument && (
        <div className="forma__pole">
          <label className="forma__etiket" htmlFor="altText">
            Алт текст
          </label>
          <input
            id="altText"
            className="forma__vhod"
            value={altText}
            maxLength={512}
            aria-invalid={greshkiPoPoleta.altText ? true : undefined}
            onChange={(event) => setAltText(event.target.value)}
          />

          {greshkiPoPoleta.altText ? (
            <p className="forma__greshka">{greshkiPoPoleta.altText}</p>
          ) : (
            <p className="forma__podskazka">
              Какво СЕ ВИЖДА на снимката, за човек, който не я вижда. „Писалка Pero Classic,
              златен писец, на тъмен фон“ — не „снимка на продукт“ и не „писалка купи сега“.
              Четецът на екрана чете точно това.
            </p>
          )}
        </div>
      )}

      <div className="forma__pole">
        <label className="forma__etiket" htmlFor="title">
          Заглавие
        </label>
        <input
          id="title"
          className="forma__vhod"
          value={title}
          maxLength={256}
          aria-invalid={greshkiPoPoleta.title ? true : undefined}
          onChange={(event) => setTitle(event.target.value)}
        />

        {greshkiPoPoleta.title ? (
          <p className="forma__greshka">{greshkiPoPoleta.title}</p>
        ) : (
          <p className="forma__podskazka">
            Името на файла в библиотеката. Показва се вместо „
            {dokument ? 'garantsiya.pdf' : 'IMG_4821.jpg'}“.
          </p>
        )}
      </div>

      <div className="forma__pole">
        <label className="forma__etiket" htmlFor="shortDescription">
          Кратко описание
        </label>
        <input
          id="shortDescription"
          className="forma__vhod"
          value={shortDescription}
          maxLength={512}
          aria-invalid={greshkiPoPoleta.shortDescription ? true : undefined}
          onChange={(event) => setShortDescription(event.target.value)}
        />

        {greshkiPoPoleta.shortDescription ? (
          <p className="forma__greshka">{greshkiPoPoleta.shortDescription}</p>
        ) : (
          <p className="forma__podskazka">
            {dokument
              ? 'Един ред за какво е документът.'
              : 'Един ред под снимката в галерията.'}
          </p>
        )}
      </div>

      <div className="forma__pole">
        <label className="forma__etiket" htmlFor="longDescription">
          Дълго описание
        </label>
        <textarea
          id="longDescription"
          className="forma__vhod mediya-detayl__tekstovo-pole"
          value={longDescription}
          maxLength={8000}
          rows={5}
          aria-invalid={greshkiPoPoleta.longDescription ? true : undefined}
          onChange={(event) => setLongDescription(event.target.value)}
        />

        {greshkiPoPoleta.longDescription ? (
          <p className="forma__greshka">{greshkiPoPoleta.longDescription}</p>
        ) : (
          <p className="forma__podskazka">
            {dokument
              ? 'Какво има вътре, ако заглавието не стига. Може да остане празно.'
              : 'За снимки, които показват нещо сложно — разрез, сравнение, схема. '
                + 'Остава празно за обикновена продуктова снимка.'}
          </p>
        )}
      </div>

      <button type="submit" className="detayl__but detayl__but--glaven" disabled={zapazva}>
        {zapazva ? 'Записване…' : 'Запиши текстовете'}
      </button>
    </form>
  );
}

interface DeystviyaProps {
  mozheDaIztriva: boolean;
  potvarzhdava: boolean;
  iztriva: boolean;
  zapochni: () => void;
  otkazhi: () => void;
  iztriy: () => void;
}

function deystviya({
  mozheDaIztriva,
  potvarzhdava,
  iztriva,
  zapochni,
  otkazhi,
  iztriy,
}: DeystviyaProps): DetailAction[] {
  if (!mozheDaIztriva) {
    return [];
  }

  // Потвърждението е в самата карта, не през `confirm()`: прозорецът на
  // браузъра се затваря с Enter — точно с клавиша, с който човек приключва
  // форма — и изглежда като чужд на панела.
  if (potvarzhdava) {
    return [
      {
        label: iztriva ? 'Изтриване…' : 'Да, изтрий файла',
        variant: 'opasen',
        onClick: iztriy,
      },
      { label: 'Откажи', onClick: otkazhi },
    ];
  }

  return [
    {
      label: 'Изтрий файла',
      variant: 'opasen',
      onClick: zapochni,
    },
  ];
}

/**
 * Версията за преглед: „gallery“, ако я има, иначе оригиналът. За малка
 * снимка „gallery“ не се прави и оригиналът е точно толкова голям.
 */
function adresNaPregleda(fayl: MediaDetail): string {
  const galeriya = fayl.renditions.find((versiya) => versiya.variant === 'gallery');

  return galeriya?.url ?? fayl.url;
}

function opishiGreshka(problem: unknown): string {
  if (!(problem instanceof ApiError)) {
    return 'Нещо се обърка. Опитай пак след малко.';
  }

  if (problem.status === 404) {
    return 'Такъв файл няма. Може да е изтрит, докато страницата е била отворена.';
  }

  return problem.message;
}
