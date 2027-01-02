import { useState } from 'react';
import { useNavigate, useParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { kogaKratko, kogaPalno, opishiDeystvie } from '../api/audit';
import { ApiError } from '../api/client';
import { vzemiRoli } from '../api/roli';
import {
  iztriyPotrebitel,
  izpratiPokanaOtnovo,
  izpratiVrazkaZaParola,
  otmeniSesiite,
  redaktirayPotrebitel,
  smeniAktivnost,
  vzemiAdresite,
  vzemiPotrebitel,
} from '../api/users';
import { SASTOYANIE_TEKST, sastoyanieNaProfil } from '../api/users';
import type { AdresNaKlient, SastoyanieKod, UserChange, UserDetail } from '../api/users';
import { useAuth } from '../auth/AuthProvider';
import { PoleSnimka } from '../components/PoleSnimka';
import { DetailPage, DetailRed } from '../components/templates/DetailPage';
import type { DetailAction, StatusTon } from '../components/templates/DetailPage';
import '../components/templates/FormPage.css';

/** Какво да се направи и какво да се каже, ако стане. */
interface Zadacha {
  izpalni: () => Promise<unknown>;
  uspeh: string;
}

export function PotrebitelDetail() {
  const { id = '' } = useParams();
  const kesh = useQueryClient();
  const navigate = useNavigate();
  const { user: azSam } = useAuth();

  const [belezhka, setBelezhka] = useState<string | null>(null);
  const [potvarzhdavano, setPotvarzhdavano] = useState<string | null>(null);

  const { data, isPending, error } = useQuery({
    queryKey: ['potrebitel', id],
    queryFn: () => vzemiPotrebitel(id),
  });

  // Адресната книга — само за четене (решение от заданието): админът вижда
  // фирмените данни за фактура, но не пипа чужди адреси.
  const adresi = useQuery({
    queryKey: ['potrebitel', id, 'adresi'],
    queryFn: () => vzemiAdresite(id),
  });

  const deystvie = useMutation({
    mutationFn: (zadacha: Zadacha) => zadacha.izpalni(),
    onSuccess: async (_, zadacha) => {
      setPotvarzhdavano(null);
      setBelezhka(zadacha.uspeh);

      await Promise.all([
        kesh.invalidateQueries({ queryKey: ['potrebitel', id] }),
        kesh.invalidateQueries({ queryKey: ['potrebiteli'] }),
      ]);
    },
    onError: (problem: unknown) => {
      setPotvarzhdavano(null);
      setBelezhka(opishiGreshka(problem));
    },
  });

  // Изтриването напуска екрана: при успех детайлът вече не съществува.
  const iztrivane = useMutation({
    mutationFn: () => iztriyPotrebitel(id),
    onSuccess: async () => {
      await kesh.invalidateQueries({ queryKey: ['potrebiteli'] });
      void navigate('/potrebiteli');
    },
    onError: (problem: unknown) => {
      setPotvarzhdavano(null);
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

  const tovaSamAz = azSam?.id === data.id;

  return (
    <DetailPage
      backTo="/potrebiteli"
      backLabel="Потребители"
      title={data.username}
      status={badzh(data)}
      meta={
        <>
          {data.fullName || 'без име'} · създаден {kogaPalno(data.createdAt)} · поръчки:{' '}
          {data.orders}
        </>
      }
      sections={[
        {
          id: 'profil',
          title: 'Профил',
          content: (
            <RedakciyaNaProfil
              key={data.id}
              potrebitel={data}
              // Собствената роля не се сменя оттук: сървърът го отказва с
              // 409 (`users.self_role_change`).
              rolyataEZaklyuchena={tovaSamAz}
              zapazva={deystvie.isPending}
              zapishi={(promyana) =>
                deystvie.mutate({
                  izpalni: () => redaktirayPotrebitel(data.id, promyana),
                  uspeh: 'Промените са записани.',
                })
              }
            />
          ),
        },
        {
          id: 'imeyl',
          title: 'Имейл',
          content: (
            <>
              <dl style={{ margin: 0 }}>
                <DetailRed label="Имейл">{data.email}</DetailRed>
              </dl>
              <p className="forma__podskazka" style={{ marginTop: 8 }}>
                Смяната на имейл иска потвърждение на новия адрес — идва с Етап 24.
              </p>
            </>
          ),
        },
        {
          id: 'saglasiya',
          title: 'Съгласия',
          content: (
            <dl style={{ margin: 0 }}>
              <DetailRed label="Общи условия">
                {data.termsAcceptedAt
                  ? `приети на ${kogaPalno(data.termsAcceptedAt)}`
                  : 'няма запис'}
              </DetailRed>
              <DetailRed label="Поверителност">
                {data.privacyAcceptedAt
                  ? `приета на ${kogaPalno(data.privacyAcceptedAt)}`
                  : 'няма запис'}
              </DetailRed>
              <DetailRed label="Бюлетин">
                {data.newsletterSubscribed ? 'да' : 'не'}
              </DetailRed>
            </dl>
          ),
        },
        {
          id: 'adresi',
          title: 'Адреси',
          content: <AdresnaKniga adresi={adresi.data} greshka={adresi.error} />,
        },
        {
          id: 'dostap',
          title: 'Достъп',
          content: (
            <dl style={{ margin: 0 }}>
              <DetailRed label="Последно влизане">{kogaPalno(data.lastLoginAt)}</DetailRed>
              <DetailRed label="Активни сесии">{data.activeSessions}</DetailRed>
              <DetailRed label="Задал ли си е парола">
                {data.hasPassword ? 'Да' : 'Не — поканата още не е приета'}
              </DetailRed>
            </dl>
          ),
        },
      ]}
      note={belezhka ?? (tovaSamAz ? 'Това е твоят профил.' : undefined)}
      actions={deystviya({
        potrebitel: data,
        tovaSamAz,
        potvarzhdavano,
        iztriva: iztrivane.isPending,
        zapochniPotvarzhdenie: (kakvo) => {
          setBelezhka(null);
          setPotvarzhdavano(kakvo);
        },
        otkazhi: () => setPotvarzhdavano(null),
        pusni: (zadacha) => deystvie.mutate(zadacha),
        iztriy: () => iztrivane.mutate(),
      })}
      history={data.recentActivity.map((red) => ({
        id: red.id,
        when: kogaKratko(red.occurredAt),
        who: red.userEmail,
        what: opishiDeystvie(red.action),
      }))}
    />
  );
}

/** Адресите само за четене, с фирмените полета за българска фактура. */
function AdresnaKniga({
  adresi,
  greshka,
}: {
  adresi: AdresNaKlient[] | undefined;
  greshka: unknown;
}) {
  if (greshka) {
    return (
      <p role="alert" style={{ color: 'var(--error)', margin: 0 }}>
        Адресите не се заредиха. Опресни страницата.
      </p>
    );
  }

  if (!adresi) {
    return <p style={{ color: 'var(--ink2)', margin: 0 }}>Зареждане…</p>;
  }

  if (adresi.length === 0) {
    return <p style={{ color: 'var(--ink2)', margin: 0 }}>Клиентът няма запазени адреси.</p>;
  }

  return (
    <div style={{ display: 'grid', gap: 14 }}>
      {adresi.map((adres) => (
        <dl key={adres.id} style={{ margin: 0 }}>
          <DetailRed label="Етикет">
            {adres.label}
            {adres.isDefaultShipping && ' · по подразбиране за доставка'}
            {adres.isDefaultBilling && ' · по подразбиране за фактуриране'}
          </DetailRed>
          <DetailRed label="Получател">{adres.recipientName || '—'}</DetailRed>
          <DetailRed label="Телефон">{adres.phone || '—'}</DetailRed>
          <DetailRed label="Адрес">
            {[adres.postalCode, adres.city, adres.line1, adres.line2]
              .filter(Boolean)
              .join(', ') || '—'}
          </DetailRed>
          {adres.isCompany && (
            <>
              <DetailRed label="Фирма">{adres.companyName ?? '—'}</DetailRed>
              <DetailRed label="ЕИК">{adres.companyRegistrationNumber ?? '—'}</DetailRed>
              <DetailRed label="ДДС №">{adres.companyVatNumber ?? '—'}</DetailRed>
              <DetailRed label="МОЛ">{adres.companyResponsiblePerson ?? '—'}</DetailRed>
            </>
          )}
        </dl>
      ))}
    </div>
  );
}

interface DeystviyaProps {
  potrebitel: UserDetail;
  tovaSamAz: boolean;
  potvarzhdavano: string | null;
  iztriva: boolean;
  zapochniPotvarzhdenie: (kakvo: string) => void;
  otkazhi: () => void;
  pusni: (zadacha: Zadacha) => void;
  iztriy: () => void;
}

/**
 * Опасните действия минават през потвърждение в самата карта, вместо през
 * `confirm()`: прозорецът на браузъра изглежда чужд на панела.
 */
function deystviya({
  potrebitel,
  tovaSamAz,
  potvarzhdavano,
  iztriva,
  zapochniPotvarzhdenie,
  otkazhi,
  pusni,
  iztriy,
}: DeystviyaProps): DetailAction[] {
  const otkaz: DetailAction = { label: 'Откажи', onClick: otkazhi };

  if (potvarzhdavano === 'izklyuchi') {
    return [
      {
        label: 'Да, изключи профила',
        variant: 'opasen',
        onClick: () =>
          pusni({
            izpalni: () => smeniAktivnost(potrebitel.id, false),
            uspeh: 'Профилът е изключен. Отворените сесии падат до петнайсет минути.',
          }),
      },
      otkaz,
    ];
  }

  if (potvarzhdavano === 'sesii') {
    return [
      {
        label: 'Да, отмени сесиите',
        variant: 'opasen',
        onClick: () =>
          pusni({
            izpalni: () => otmeniSesiite(potrebitel.id),
            uspeh: 'Сесиите са отменени. Човекът ще трябва да влезе наново.',
          }),
      },
      otkaz,
    ];
  }

  if (potvarzhdavano === 'iztrij') {
    return [
      {
        label: iztriva ? 'Изтриване…' : 'Да, изтрий профила',
        variant: 'opasen',
        onClick: iztriy,
      },
      otkaz,
    ];
  }

  const spisak: DetailAction[] = [];

  if (potrebitel.isActive) {
    // Собственият профил не се изключва — сървърът отказва с 409.
    if (!tovaSamAz) {
      spisak.push({
        label: 'Изключи профила',
        variant: 'opasen',
        onClick: () => zapochniPotvarzhdenie('izklyuchi'),
      });
    }
  } else {
    spisak.push({
      label: 'Включи профила',
      variant: 'glaven',
      onClick: () =>
        pusni({
          izpalni: () => smeniAktivnost(potrebitel.id, true),
          uspeh: 'Профилът е включен.',
        }),
    });
  }

  if (potrebitel.activeSessions > 0) {
    spisak.push({
      label: 'Отмени сесиите',
      onClick: () => zapochniPotvarzhdenie('sesii'),
    });
  }

  if (potrebitel.hasPassword) {
    // Р9: админът не вижда и не задава парола — праща връзка за смяна по
    // потока на забравената парола (решение 7).
    spisak.push({
      label: 'Изпрати връзка за смяна на паролата',
      onClick: () =>
        pusni({
          izpalni: () => izpratiVrazkaZaParola(potrebitel.id),
          uspeh: `Връзката е изпратена на ${potrebitel.email}. Важи един час.`,
        }),
    });
  } else {
    // Нова покана има смисъл само докато профилът няма парола.
    spisak.push({
      label: 'Изпрати поканата отново',
      onClick: () =>
        pusni({
          izpalni: () => izpratiPokanaOtnovo(potrebitel.id),
          uspeh: 'Поканата е изпратена отново. Старата връзка вече не важи.',
        }),
    });
  }

  // Изтриване (решение 6): не себе си — сървърът отказва с 409, а бутон,
  // който винаги връща грешка, е по-лош от липсващ.
  if (!tovaSamAz) {
    spisak.push({
      label: 'Изтрий профила',
      variant: 'opasen',
      onClick: () => zapochniPotvarzhdenie('iztrij'),
    });
  }

  return spisak;
}

interface RedakciyaProps {
  potrebitel: UserDetail;
  rolyataEZaklyuchena: boolean;
  zapazva: boolean;
  zapishi: (promyana: UserChange) => void;
}

function RedakciyaNaProfil({
  potrebitel,
  rolyataEZaklyuchena,
  zapazva,
  zapishi,
}: RedakciyaProps) {
  const [firstName, setFirstName] = useState(potrebitel.firstName ?? '');
  const [lastName, setLastName] = useState(potrebitel.lastName ?? '');
  const [role, setRole] = useState(potrebitel.role ?? '');
  const [snimka, setSnimka] = useState<string | null>(potrebitel.avatarMediaFileId);

  // Всички роли от базата (решение 2) — включително Клиент и собствените.
  const roli = useQuery({ queryKey: ['roli'], queryFn: vzemiRoli });

  function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();

    zapishi({
      // Празното поле значи „без име“, не низ от нула знака.
      firstName: firstName.trim() || null,
      lastName: lastName.trim() || null,
      role,
      avatarMediaFileId: snimka,
    });
  }

  return (
    <form className="forma" onSubmit={onSubmit}>
      <div className="forma__pole">
        <label className="forma__etiket" htmlFor="username">
          Потребителско име
        </label>
        <input id="username" className="forma__vhod" value={potrebitel.username} disabled />
        {/* Сървърно правило, не само изключено поле: заявката за редакция
            изобщо няма такова поле (решение 5). */}
        <p className="forma__podskazka">
          Сменя го само самият потребител от своя профил.
        </p>
      </div>

      <div className="forma__pole">
        <label className="forma__etiket" htmlFor="firstName">
          Име
        </label>
        <input
          id="firstName"
          className="forma__vhod"
          value={firstName}
          maxLength={100}
          onChange={(event) => setFirstName(event.target.value)}
        />
      </div>

      <div className="forma__pole">
        <label className="forma__etiket" htmlFor="lastName">
          Фамилия
        </label>
        <input
          id="lastName"
          className="forma__vhod"
          value={lastName}
          maxLength={100}
          onChange={(event) => setLastName(event.target.value)}
        />
      </div>

      <div className="forma__pole">
        <label className="forma__etiket" htmlFor="role">
          Роля <span aria-hidden="true">*</span>
        </label>
        <select
          id="role"
          className="forma__vhod"
          value={role}
          disabled={rolyataEZaklyuchena}
          onChange={(event) => setRole(event.target.value)}
        >
          {/* Профил с отнета роля показва празен избор, докато не се избере. */}
          {role === '' && <option value="">— без роля —</option>}
          {(roli.data ?? []).map((rolya) => (
            <option key={rolya.id} value={rolya.name}>
              {rolya.name}
            </option>
          ))}
        </select>

        {rolyataEZaklyuchena ? (
          <p className="forma__podskazka">Собствената роля се сменя от друг администратор.</p>
        ) : (
          <p className="forma__podskazka">
            Смяната на ролята отменя всички отворени сесии — ролите пътуват в самия токен.
          </p>
        )}
      </div>

      <PoleSnimka
        label="Снимка на профила"
        izbrano={snimka}
        hint="От медийната библиотека. Без снимка се показва неутралното „човече“."
        onSmyana={setSnimka}
      />

      <button type="submit" className="detayl__but detayl__but--glaven" disabled={zapazva}>
        {zapazva ? 'Записване…' : 'Запиши промените'}
      </button>
    </form>
  );
}

/** Представянето в детайла: бадж с етикет и тон. */
function badzh(potrebitel: UserDetail): { label: string; tone: StatusTon } {
  const kod = sastoyanieNaProfil(potrebitel);

  const tonove: Record<SastoyanieKod, StatusTon> = {
    aktiven: 'uspeh',
    chaka_pokana: 'chakane',
    izklyuchen: 'greshka',
  };

  return { label: SASTOYANIE_TEKST[kod], tone: tonove[kod] };
}

function opishiGreshka(problem: unknown): string {
  if (!(problem instanceof ApiError)) {
    return 'Нещо се обърка. Опитай пак след малко.';
  }

  if (problem.status === 404) {
    return 'Такъв профил няма. Може да е изтрит, докато страницата е била отворена.';
  }

  // 409 и 400 носят съобщение, съставено от сървъра — то е по-точно от
  // всичко, което панелът би могъл да отгатне.
  return problem.message;
}
