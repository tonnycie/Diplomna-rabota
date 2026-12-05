import { useState } from 'react';
import { useParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { kogaKratko, kogaPalno, opishiDeystvie } from '../api/audit';
import { ApiError } from '../api/client';
import {
  izpratiPokanaOtnovo,
  otmeniSesiite,
  redaktirayPotrebitel,
  smeniAktivnost,
  vzemiPotrebitel,
} from '../api/users';
import { SASTOYANIE_TEKST, sastoyanieNaProfil } from '../api/users';
import type { SastoyanieKod, UserChange, UserDetail } from '../api/users';
import { ROLES, useAuth } from '../auth/AuthProvider';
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
  const { user: azSam } = useAuth();

  const [belezhka, setBelezhka] = useState<string | null>(null);
  const [potvarzhdavano, setPotvarzhdavano] = useState<string | null>(null);

  const { data, isPending, error } = useQuery({
    queryKey: ['potrebitel', id],
    queryFn: () => vzemiPotrebitel(id),
  });

  const deystvie = useMutation({
    mutationFn: (zadacha: Zadacha) => zadacha.izpalni(),
    onSuccess: async (_, zadacha) => {
      setPotvarzhdavano(null);
      setBelezhka(zadacha.uspeh);

      // И детайлът, и списъкът остаряват: ролята и състоянието се виждат и
      // в таблицата, а човекът често се връща там веднага.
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
      title={data.fullName || data.email}
      status={badzh(data)}
      meta={
        <>
          {data.email} · създаден {kogaPalno(data.createdAt)} · активни сесии:{' '}
          {data.activeSessions}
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
              // 409 (`users.self_role_change`), за да не може последният
              // администратор да си отнеме достъпа с едно щракване.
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
        zapochniPotvarzhdenie: (kakvo) => {
          setBelezhka(null);
          setPotvarzhdavano(kakvo);
        },
        otkazhi: () => setPotvarzhdavano(null),
        pusni: (zadacha) => deystvie.mutate(zadacha),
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

interface DeystviyaProps {
  potrebitel: UserDetail;
  tovaSamAz: boolean;
  potvarzhdavano: string | null;
  zapochniPotvarzhdenie: (kakvo: string) => void;
  otkazhi: () => void;
  pusni: (zadacha: Zadacha) => void;
}

/**
 * Опасните действия минават през потвърждение в самата карта, вместо през
 * `confirm()`: прозорецът на браузъра изглежда като чужд на панела и се
 * затваря с Enter, тоест точно с клавиша, с който човек приключва форма.
 */
function deystviya({
  potrebitel,
  tovaSamAz,
  potvarzhdavano,
  zapochniPotvarzhdenie,
  otkazhi,
  pusni,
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

  const spisak: DetailAction[] = [];

  if (potrebitel.isActive) {
    // Собственият профил не се изключва — сървърът отказва с 409. Бутон,
    // който винаги връща грешка, е по-лош от липсващ бутон.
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

  // Нова покана има смисъл само докато профилът няма парола. На профил с
  // парола сървърът отказва с 409 — администратор не бива да издава връзка
  // за достъп до чуждо действащо профилче.
  if (!potrebitel.hasPassword) {
    spisak.push({
      label: 'Изпрати поканата отново',
      onClick: () =>
        pusni({
          izpalni: () => izpratiPokanaOtnovo(potrebitel.id),
          uspeh: 'Поканата е изпратена отново. Старата връзка вече не важи.',
        }),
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
  const [role, setRole] = useState(potrebitel.role ?? ROLES.editor);

  function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();

    zapishi({
      // Празното поле значи „без име“, не низ от нула знака: иначе в базата
      // остава стойност, която изглежда като попълнена.
      firstName: firstName.trim() || null,
      lastName: lastName.trim() || null,
      role,
    });
  }

  return (
    <form className="forma" onSubmit={onSubmit}>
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
          <option value={ROLES.administrator}>{ROLES.administrator}</option>
          <option value={ROLES.manager}>{ROLES.manager}</option>
          <option value={ROLES.editor}>{ROLES.editor}</option>
        </select>

        {rolyataEZaklyuchena ? (
          <p className="forma__podskazka">Собствената роля се сменя от друг администратор.</p>
        ) : (
          <p className="forma__podskazka">
            Смяната на ролята отменя всички отворени сесии — ролите пътуват в самия токен.
          </p>
        )}
      </div>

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

  // 409 и 400 носят съобщение, съставено от сървъра: „Не можеш да
  // деактивираш собствения си профил“ и подобните. То е по-точно от всичко,
  // което панелът би могъл да отгатне.
  return problem.message;
}
