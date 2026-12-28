import { api } from './client';

// --- Галерия --------------------------------------------------------------

/**
 * Един ред от галерията. `libraryAltText` е alt текстът от библиотеката, а
 * `altText` — този за конкретния продукт: една и съща снимка може да служи на
 * два продукта с различен смисъл. Полето показва библиотечния като заместващ
 * текст, за да се вижда какво ще отиде на страницата, ако своят остане празен.
 */
export interface ProductImage {
  id: string;
  mediaAssetId: string;
  sortOrder: number;
  role: string | null;
  altText: string | null;
  libraryAltText: string | null;
  url: string;
  thumbUrl: string | null;
  width: number;
  height: number;

  /** Вариантите, които показват тази снимка. Празно значи обща за продукта. */
  variantIds: string[];

  /**
   * Името за човек: заглавието, а без него името при качването (Р228).
   * Сървърът го праща винаги; по избор е само заради местните редове, които
   * старият таб „Галерия“ сглобява, преди записът да се върне.
   */
  fileName?: string;
}

/** Празно `id` значи нов ред; подадено значи „този ред“, не нов. */
export interface ProductImageInput {
  id: string | null;
  mediaAssetId: string;
  role: string | null;
  altText: string | null;
}

/**
 * Ролите от проучването: минимум шест изображения, четири от тях назовани по
 * предназначение. Ролята не е етикет за показване — тя е контролен списък,
 * затова екранът казва кои липсват, вместо да приеме шест случайни снимки за
 * готова галерия.
 */
export const ROLI_NA_SNIMKA = [
  { kod: 'Main', etiket: 'Главна', podskazka: 'Първата в галерията и в решетката на каталога.' },
  { kod: 'Scale', etiket: 'Мащаб', podskazka: 'Предметът до нещо познато — ръка, тетрадка.' },
  { kod: 'Texture', etiket: 'Текстура', podskazka: 'Близък план: лак, гравюра, обков.' },
  { kod: 'InHand', etiket: 'В ръка', podskazka: 'В употреба, за да се види размерът и хватката.' },
  { kod: 'Box', etiket: 'Кутия', podskazka: 'Кутията и комплектацията.' },
  { kod: 'Detail', etiket: 'Детайл', podskazka: 'Клипс, перо отблизо, гравиран надпис.' },
] as const;

/** Четирите роли, които проучването назовава. Главната се иска при публикуване. */
export const PREPORACHANI_ROLI = ['Scale', 'Texture', 'InHand', 'Box'];

export function imeNaRolya(kod: string | null): string {
  if (!kod) {
    return 'без роля';
  }

  return ROLI_NA_SNIMKA.find((rolya) => rolya.kod === kod)?.etiket ?? kod;
}

export function vzemiGaleriyata(produkt: string): Promise<ProductImage[]> {
  return api.get<ProductImage[]>(`/api/products/${produkt}/images`);
}

/** Цялата галерия наведнъж: редът в списъка става редът в галерията. */
export function zadaiGaleriyata(
  produkt: string,
  images: ProductImageInput[],
): Promise<ProductImage[]> {
  return api.put<ProductImage[]>(`/api/products/${produkt}/images`, { images });
}

// --- 360° изглед ------------------------------------------------------------

/**
 * Един кадър от 360° галерията. По-прост от реда на галерията: без роля, без
 * alt текст и без варианти — кадърът е стъпка от завъртането, а редът му е
 * самото завъртане.
 */
export interface SpinImage {
  id: string;
  mediaAssetId: string;
  sortOrder: number;
  url: string;
  thumbUrl: string | null;
  width: number;
  height: number;

  /** Името за човек: заглавието, а без него името при качването. */
  fileName: string;
}

/** Празно `id` значи нов кадър; подадено значи „този ред“, не нов. */
export interface SpinImageInput {
  id: string | null;
  mediaAssetId: string;
}

export function vzemiSpin360(produkt: string): Promise<SpinImage[]> {
  return api.get<SpinImage[]>(`/api/products/${produkt}/spin-images`);
}

/** Всички кадри наведнъж: редът в списъка е редът на въртене. */
export function zadaiSpin360(
  produkt: string,
  images: SpinImageInput[],
): Promise<SpinImage[]> {
  return api.put<SpinImage[]>(`/api/products/${produkt}/spin-images`, { images });
}

// --- Спецификации ---------------------------------------------------------

export interface ProductSpecValue {
  attributeValueId: string | null;
  valueName: string | null;
  shortLabel: string | null;
  swatchHex: string | null;
  swatchHex2: string | null;
  rawValue: string | null;
}

/**
 * Един атрибут със стойностите му за този продукт — един ред на АТРИБУТ, не
 * на стойност: „материал: месинг и лак“ е едно свойство с две стойности.
 */
export interface ProductSpecItem {
  attributeId: string;
  name: string;
  slug: string;
  inputKind: string;
  unit: string | null;
  attributeGroupId: string | null;
  groupName: string | null;
  groupSortOrder: number;
  sortOrder: number;

  /**
   * Атрибутът е в набора на категорията. Невярно значи стойност, останала от
   * предишна категория: продуктът е преместен, а стойността е още тук.
   */
  inCategorySet: boolean;

  /**
   * Акцент (Р80): показва ли се това свойство в блока „Накратко“ над
   * описанието на продуктовата страница. Отметката е на АТРИБУТА, не на
   * отделната стойност.
   */
  isHighlight: boolean;

  values: ProductSpecValue[];
}

export interface ProductSpecsResult {
  productId: string;
  categoryId: string;
  inheritedFromCategoryId: string | null;
  inheritedFromName: string | null;
  specs: ProductSpecItem[];
}

export interface ProductSpecInput {
  attributeId: string;
  attributeValueId: string | null;
  rawValue: string | null;

  /** Акцент (Р80). Праща се с всеки ред на атрибута. */
  isHighlight: boolean;
}

export function vzemiSpecifikaciite(produkt: string): Promise<ProductSpecsResult> {
  return api.get<ProductSpecsResult>(`/api/products/${produkt}/specs`);
}

export function zadaiSpecifikaciite(
  produkt: string,
  specs: ProductSpecInput[],
): Promise<ProductSpecsResult> {
  return api.put<ProductSpecsResult>(`/api/products/${produkt}/specs`, { specs });
}

// --- Съвместимост ---------------------------------------------------------

export interface CompatibleProduct {
  id: string;
  name: string;
  slug: string;
  kind: string;
  status: string;
  brandName: string | null;
  mainImageMediaAssetId: string | null;
  thumbUrl: string | null;
  minPrice: number | null;
  sortOrder: number;
}

/**
 * Двете посоки на четене от една таблица (Р44). `fitsOn` са инструментите, на
 * които този продукт пасва; `consumables` — консумативите и аксесоарите,
 * които пасват на него. И двете се редактират от този екран, защото
 * редакторът е на страницата на писалката, когато закача патрончетата.
 */
export interface ProductCompatibilityResult {
  fitsOn: CompatibleProduct[];
  consumables: CompatibleProduct[];
}

export function vzemiSavmestimostta(produkt: string): Promise<ProductCompatibilityResult> {
  return api.get<ProductCompatibilityResult>(`/api/products/${produkt}/compatibility`);
}

/**
 * Сменя само консумативите. „Пасва на“ не се вижда в „Свързани продукти“, затова се чете
 * точно преди записа и се връща, каквото е: прочетено по-рано, то може да е старо и
 * записът би изтрил закаченото междувременно от другата страна.
 */
export async function zadaiKonsumativite(
  produkt: string,
  consumables: string[],
): Promise<ProductCompatibilityResult> {
  const { fitsOn } = await vzemiSavmestimostta(produkt);

  return zadaiSavmestimostta(
    produkt,
    fitsOn.map(({ id }) => id),
    consumables,
  );
}

export function zadaiSavmestimostta(
  produkt: string,
  fitsOn: string[],
  consumables: string[],
): Promise<ProductCompatibilityResult> {
  return api.put<ProductCompatibilityResult>(`/api/products/${produkt}/compatibility`, {
    fitsOn,
    consumables,
  });
}

// --- Свързани продукти ----------------------------------------------------

/**
 * „От по-висок клас“ и „Допълващи продукти“ (Р212). Един продукт може да е и в двата:
 * единият се показва на страницата, другият в количката.
 */
export interface ProductLinksResult {
  upsells: CompatibleProduct[];
  complements: CompatibleProduct[];
}

export function vzemiVrazkite(produkt: string): Promise<ProductLinksResult> {
  return api.get<ProductLinksResult>(`/api/products/${produkt}/links`);
}

export function zadaiVrazkite(
  produkt: string,
  upsells: string[],
  complements: string[],
): Promise<ProductLinksResult> {
  return api.put<ProductLinksResult>(`/api/products/${produkt}/links`, { upsells, complements });
}

// --- Вариации ---------------------------------------------------------------

/**
 * Членовете на групата вариации (Р221), по общия ред, ВКЛЮЧИТЕЛНО самия
 * продукт. Продукт без група връща списък само със себе си.
 */
export interface ProductVariationsResult {
  members: CompatibleProduct[];
}

export function vzemiVariaciite(produkt: string): Promise<ProductVariationsResult> {
  return api.get<ProductVariationsResult>(`/api/products/${produkt}/variations`);
}

/**
 * Целият списък наведнъж, включително самия продукт; редът на ид-тата е
 * редът на кръгчетата. Списък само от самия продукт значи „напусни групата“.
 */
export function zadaiVariaciite(
  produkt: string,
  memberIds: string[],
): Promise<ProductVariationsResult> {
  return api.put<ProductVariationsResult>(`/api/products/${produkt}/variations`, { memberIds });
}
