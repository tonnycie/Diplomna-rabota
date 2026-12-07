import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router';

import { Pole } from '../components/Pole';
import { FormPage } from '../components/templates/FormPage';
import type { FormTab } from '../components/templates/FormPage';

interface ProduktForma {
  ime: string;
  sku: string;
  kategoria: string;
  opisanie: string;
  cena: string;
  staraCena: string;
  nalichnost: string;
  slug: string;
  metaZaglavie: string;
  metaOpisanie: string;
}

const PRAZNA: ProduktForma = {
  ime: '',
  sku: '',
  kategoria: 'Писалки',
  opisanie: '',
  cena: '',
  staraCena: '',
  nalichnost: '0',
  slug: '',
  metaZaglavie: '',
  metaOpisanie: '',
};

/* Кое поле в кой таб живее — за да скочим на таба с първата грешка
   и да сложим броя грешки до името му. */
const POLETA_PO_TAB: Record<string, (keyof ProduktForma)[]> = {
  osnovni: ['ime', 'sku', 'kategoria', 'opisanie'],
  ceni: ['cena', 'staraCena', 'nalichnost'],
  seo: ['slug', 'metaZaglavie', 'metaOpisanie'],
};

type Greshki = Partial<Record<keyof ProduktForma, string>>;

function proveri(form: ProduktForma): Greshki {
  const greshki: Greshki = {};

  if (form.ime.trim().length < 3) {
    greshki.ime = 'Името е задължително и е поне 3 знака.';
  }

  if (!/^[A-Z]{2}-\d{3}$/.test(form.sku.trim())) {
    greshki.sku = 'Кодът е във вида AB-123.';
  }

  const cena = Number(form.cena.replace(',', '.'));

  if (!form.cena.trim() || Number.isNaN(cena) || cena <= 0) {
    greshki.cena = 'Цената е число, по-голямо от нула.';
  }

  const stara = Number(form.staraCena.replace(',', '.'));

  if (form.staraCena.trim() && (Number.isNaN(stara) || stara <= cena)) {
    greshki.staraCena = 'Старата цена трябва да е по-висока от текущата.';
  }

  const nalichnost = Number(form.nalichnost);

  if (!Number.isInteger(nalichnost) || nalichnost < 0) {
    greshki.nalichnost = 'Наличността е цяло число, нула или повече.';
  }

  if (form.slug.trim() && !/^[a-z0-9-]+$/.test(form.slug.trim())) {
    greshki.slug = 'Само малки латински букви, цифри и тирета.';
  }

  if (form.metaZaglavie.length > 60) {
    greshki.metaZaglavie = `Максимум 60 знака (сега ${form.metaZaglavie.length}).`;
  }

  return greshki;
}

export function ProduktForm() {
  const navigate = useNavigate();

  const [form, setForm] = useState<ProduktForma>(PRAZNA);
  const [nachalna, setNachalna] = useState<ProduktForma>(PRAZNA);
  const [greshki, setGreshki] = useState<Greshki>({});
  const [tab, setTab] = useState('osnovni');
  const [saving, setSaving] = useState(false);
  const [izhod, setIzhod] = useState<string | null>(null);

  const dirty = JSON.stringify(form) !== JSON.stringify(nachalna);

  // Излизаме чак след рендера, в който dirty вече е false — иначе
  // собственото ни предупреждение би блокирало успешния запис.
  useEffect(() => {
    if (izhod) {
      void navigate(izhod);
    }
  }, [izhod, navigate]);

  function smeni<K extends keyof ProduktForma>(key: K, value: string) {
    setForm((old) => ({ ...old, [key]: value }));
    setGreshki((old) => ({ ...old, [key]: undefined }));
  }

  async function zapazi(iNov: boolean) {
    const namereni = proveri(form);
    setGreshki(namereni);

    const parvo = Object.keys(namereni)[0] as keyof ProduktForma | undefined;

    if (parvo) {
      const tabNaGreshka = Object.keys(POLETA_PO_TAB).find((id) =>
        POLETA_PO_TAB[id]?.includes(parvo),
      );

      if (tabNaGreshka) {
        setTab(tabNaGreshka);
      }

      return;
    }

    setSaving(true);
    await new Promise((resolve) => setTimeout(resolve, 400)); // вместо заявка към API
    setSaving(false);

    if (iNov) {
      setForm(PRAZNA);
      setNachalna(PRAZNA);
      setTab('osnovni');
      return;
    }

    setNachalna(form);
    setIzhod('/produkti');
  }

  const tabove: FormTab[] = [
    {
      id: 'osnovni',
      label: 'Основни',
      errors: POLETA_PO_TAB.osnovni?.filter((key) => greshki[key]).length,
      content: (
        <>
          <div className="forma__red">
            <Pole id="ime" label="Име" required error={greshki.ime}>
              {(field) => (
                <input
                  {...field}
                  className="forma__vhod"
                  value={form.ime}
                  onChange={(event) => smeni('ime', event.target.value)}
                />
              )}
            </Pole>

            <Pole id="sku" label="Код" required hint="Например MK-001." error={greshki.sku}>
              {(field) => (
                <input
                  {...field}
                  className="forma__vhod"
                  value={form.sku}
                  onChange={(event) => smeni('sku', event.target.value.toUpperCase())}
                />
              )}
            </Pole>
          </div>

          <Pole id="kategoria" label="Категория" error={greshki.kategoria}>
            {(field) => (
              <select
                {...field}
                className="forma__vhod"
                value={form.kategoria}
                onChange={(event) => smeni('kategoria', event.target.value)}
              >
                <option>Писалки</option>
                <option>Мастила</option>
                <option>Комплекти</option>
                <option>Аксесоари</option>
                <option>Консумативи</option>
              </select>
            )}
          </Pole>

          <Pole id="opisanie" label="Описание" error={greshki.opisanie}>
            {(field) => (
              <textarea
                {...field}
                className="forma__vhod"
                value={form.opisanie}
                onChange={(event) => smeni('opisanie', event.target.value)}
              />
            )}
          </Pole>
        </>
      ),
    },
    {
      id: 'ceni',
      label: 'Цени и наличност',
      errors: POLETA_PO_TAB.ceni?.filter((key) => greshki[key]).length,
      content: (
        <div className="forma__red">
          <Pole id="cena" label="Цена (EUR)" required error={greshki.cena}>
            {(field) => (
              <input
                {...field}
                className="forma__vhod"
                inputMode="decimal"
                value={form.cena}
                onChange={(event) => smeni('cena', event.target.value)}
              />
            )}
          </Pole>

          <Pole
            id="staraCena"
            label="Стара цена (EUR)"
            hint="Остави празно, ако няма намаление."
            error={greshki.staraCena}
          >
            {(field) => (
              <input
                {...field}
                className="forma__vhod"
                inputMode="decimal"
                value={form.staraCena}
                onChange={(event) => smeni('staraCena', event.target.value)}
              />
            )}
          </Pole>

          <Pole id="nalichnost" label="Наличност" required error={greshki.nalichnost}>
            {(field) => (
              <input
                {...field}
                className="forma__vhod"
                inputMode="numeric"
                value={form.nalichnost}
                onChange={(event) => smeni('nalichnost', event.target.value)}
              />
            )}
          </Pole>
        </div>
      ),
    },
    {
      id: 'seo',
      label: 'SEO',
      errors: POLETA_PO_TAB.seo?.filter((key) => greshki[key]).length,
      content: (
        <>
          <Pole
            id="slug"
            label="Адрес на страницата"
            hint="Остави празно и ще се сметне от името."
            error={greshki.slug}
          >
            {(field) => (
              <input
                {...field}
                className="forma__vhod"
                value={form.slug}
                onChange={(event) => smeni('slug', event.target.value)}
              />
            )}
          </Pole>

          <Pole
            id="metaZaglavie"
            label="Meta заглавие"
            hint={`${form.metaZaglavie.length} от 60 знака.`}
            error={greshki.metaZaglavie}
          >
            {(field) => (
              <input
                {...field}
                className="forma__vhod"
                value={form.metaZaglavie}
                onChange={(event) => smeni('metaZaglavie', event.target.value)}
              />
            )}
          </Pole>

          <Pole id="metaOpisanie" label="Meta описание" error={greshki.metaOpisanie}>
            {(field) => (
              <textarea
                {...field}
                className="forma__vhod"
                value={form.metaOpisanie}
                onChange={(event) => smeni('metaOpisanie', event.target.value)}
              />
            )}
          </Pole>
        </>
      ),
    },
  ];

  return (
    <FormPage
      title="Нов продукт"
      description="Примерна форма — в Етап 5 записва в базата."
      tabs={tabove}
      activeTab={tab}
      onTabChange={setTab}
      dirty={dirty}
      saving={saving}
      onSave={() => void zapazi(false)}
      onSaveAndNew={() => void zapazi(true)}
      onCancel={() => void navigate('/produkti')}
    />
  );
}