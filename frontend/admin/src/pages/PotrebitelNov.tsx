import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router';
import { useMutation, useQueryClient } from '@tanstack/react-query';

import { ApiError } from '../api/client';
import { sazdayPotrebitel } from '../api/users';
import { ROLES } from '../auth/AuthProvider';
import { Pole } from '../components/Pole';
import { FormPage } from '../components/templates/FormPage';

export function PotrebitelNov() {
  const navigate = useNavigate();
  const kesh = useQueryClient();

  const [email, setEmail] = useState('');
  const [firstName, setFirstName] = useState('');
  const [lastName, setLastName] = useState('');
  const [role, setRole] = useState<string>(ROLES.editor);

  const [greshkiPoPoleta, setGreshkiPoPoleta] = useState<Record<string, string>>({});
  const [obshtaGreshka, setObshtaGreshka] = useState<string | null>(null);

  // Къде да отидем след успех. Навигацията е в useEffect, а не в onSuccess,
  // защото FormPage пази от напускане при незаписани промени: ако се тръгне
  // в същия такт, пазачът още вижда старото „има промени“ и показва диалога
  // „Имаш незаписани промени“ точно след успешно записване.
  const [kamId, setKamId] = useState<string | null>(null);

  const imaVhod =
    email.trim() !== '' || firstName.trim() !== '' || lastName.trim() !== '';

  const dirty = kamId === null && imaVhod;

  useEffect(() => {
    if (kamId) {
      void navigate(`/potrebiteli/${kamId}`);
    }
  }, [kamId, navigate]);

  const pokana = useMutation({
    mutationFn: () =>
      sazdayPotrebitel({
        email: email.trim(),
        firstName: firstName.trim() || null,
        lastName: lastName.trim() || null,
        role,
      }),
    onSuccess: async (nov) => {
      await kesh.invalidateQueries({ queryKey: ['potrebiteli'] });
      setKamId(nov.id);
    },
    onError: (problem: unknown) => {
      if (problem instanceof ApiError && problem.errors) {
        setGreshkiPoPoleta(poPoleta(problem.errors));
        setObshtaGreshka(null);
        return;
      }

      setGreshkiPoPoleta({});
      setObshtaGreshka(opishiGreshka(problem));
    },
  });

  function zapishi() {
    setGreshkiPoPoleta({});
    setObshtaGreshka(null);
    pokana.mutate();
  }

  return (
    <FormPage
      title="Покани човек"
      description="Профилът се създава без парола. Поканеният си я задава сам по връзката от писмото — така паролата не минава през никого другиго."
      tabs={[
        {
          id: 'profil',
          label: 'Профил',
          errors: Object.keys(greshkiPoPoleta).length || undefined,
          content: (
            <>
              {obshtaGreshka && (
                <p className="forma__greshka" role="alert">
                  {obshtaGreshka}
                </p>
              )}

              <Pole id="email" label="Имейл" required error={greshkiPoPoleta.email}>
                {(rekviziti) => (
                  <input
                    {...rekviziti}
                    className="forma__vhod"
                    type="email"
                    autoComplete="off"
                    maxLength={256}
                    value={email}
                    onChange={(event) => setEmail(event.target.value)}
                  />
                )}
              </Pole>

              <Pole id="firstName" label="Име" error={greshkiPoPoleta.firstName}>
                {(rekviziti) => (
                  <input
                    {...rekviziti}
                    className="forma__vhod"
                    maxLength={100}
                    value={firstName}
                    onChange={(event) => setFirstName(event.target.value)}
                  />
                )}
              </Pole>

              <Pole id="lastName" label="Фамилия" error={greshkiPoPoleta.lastName}>
                {(rekviziti) => (
                  <input
                    {...rekviziti}
                    className="forma__vhod"
                    maxLength={100}
                    value={lastName}
                    onChange={(event) => setLastName(event.target.value)}
                  />
                )}
              </Pole>

              <Pole
                id="role"
                label="Роля"
                required
                error={greshkiPoPoleta.role}
                hint="Администраторът вижда всичко. Управителят — поръчки и каталог. Редакторът — каталог и съдържание."
              >
                {(rekviziti) => (
                  <select
                    {...rekviziti}
                    className="forma__vhod"
                    value={role}
                    onChange={(event) => setRole(event.target.value)}
                  >
                    <option value={ROLES.administrator}>{ROLES.administrator}</option>
                    <option value={ROLES.manager}>{ROLES.manager}</option>
                    <option value={ROLES.editor}>{ROLES.editor}</option>
                  </select>
                )}
              </Pole>
            </>
          ),
        },
      ]}
      activeTab="profil"
      onTabChange={() => undefined}
      dirty={dirty}
      saving={pokana.isPending}
      onSave={zapishi}
      onCancel={() => void navigate('/potrebiteli')}
    />
  );
}

/**
 * ModelState праща имената на свойствата с главна буква („Email“), а полетата
 * тук са с малка. Без това привеждане грешката пристига, но не се показва
 * под нито едно поле и формата изглежда просто мълчалива.
 */
function poPoleta(errors: Record<string, string[]>): Record<string, string> {
  const rezultat: Record<string, string> = {};

  for (const [pole, spisak] of Object.entries(errors)) {
    if (spisak.length === 0) {
      continue;
    }

    rezultat[pole.charAt(0).toLowerCase() + pole.slice(1)] = spisak.join(' ');
  }

  return rezultat;
}

function opishiGreshka(problem: unknown): string {
  if (!(problem instanceof ApiError)) {
    return 'Нещо се обърка. Опитай пак след малко.';
  }

  // „Вече има профил с този имейл“ и подобните идват от сървъра готови.
  return problem.message;
}
