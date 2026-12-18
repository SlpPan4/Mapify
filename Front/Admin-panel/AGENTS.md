# Mapify Admin Panel — инструкция для AI-агентов

> Этот файл описывает фронтенд-часть Mapify Admin Panel. Проект — админ-панель для модерации игровых стратегий Rainbow Six Siege.
> Ориентируйся на фактическое содержимое репозитория; не делай предположений о стеке, которого нет в коде.

## Обзор проекта

Mapify Admin Panel — одностраничное веб-приложение (SPA), написанное на Vue 3. Оно предоставляет UI для:

- просмотра дашборда с pending-заявками и общей статистикой;
- модерации заявок на стратки и категории (approve / reject / просмотр);
- strategy management (CRUD, category/operator/bombsite assignments, and name/side/map/bombsite/category/operator filters; bombsite options depend on the selected map);
- category management (create/edit/delete, protected side changes and deletion, public-strat usage counts, and a per-category strategy list);
- map and bombsite management (CRUD; map deletion is blocked while strats reference it);
- operator management (view/create/edit/delete, with loading/empty/error states and protected deletion/side changes).

Бэкенд — отдельный ASP.NET Core проект, расположенный в `C:/prog/Mapify/Back/MapifyBackend`. Фронтенд общается с ним по REST API.

## Технологический стек

- **Фреймворк:** Vue 3 (`^3.5.40`), Composition API, `<script setup>`.
- **Сборщик:** Vite 8 (`^8.2.0`) с плагином `@vitejs/plugin-vue`.
- **Стили:** Tailwind CSS v4 (`^4.3.3`) через `@tailwindcss/vite`.
- **Роутинг:** Vue Router 4 (`^5.2.0`), режим `createWebHistory`.
- **HTTP-клиент:** собственная обёртка над `fetch` (`src/api/client.js`), никаких axios/Apollo нет.
- **Уведомления:** собственный composable `useToast` (`src/composables/useToast.js`).
- **Глобальное состояние:** в проекте **нет Pinia/Vuex**; состояние держится в компонентах через `ref`/`computed`.

Рабочее приложение находится в подкаталоге `admin-panel/`; в корне `Front/Admin-panel/` остались только `AGENTS.md`, `DOCKERFILE` и `plan.md` (старый манифест с Element Plus/Pinia удалён).

## Структура репозитория

```text
C:/prog/Mapify/Front/Admin-panel
├── AGENTS.md                 # этот файл
├── DOCKERFILE                # dev-контейнер с Vite (npm run dev -- --host)
├── plan.md                   # план/статус работы над проектом
└── admin-panel/              # рабочее Vue 3 приложение
    ├── package.json          # манифест приложения
    ├── vite.config.js        # конфиг Vite
    ├── index.html            # точка входа
    ├── .env.example          # образец VITE_API_KEY (реальный .env в .gitignore)
    ├── README.md             # стандартный README от шаблона Vue 3 + Vite
    ├── SESSION_STATE.md      # заметки по состоянию сессии (ручные команды, известные ограничения)
    ├── FIGMA_PROMPT.md       # промпт для генерации дизайна в Figma
    ├── dist/                 # результат production-сборки
    ├── public/               # статические assets
    └── src/
        ├── main.js           # создание приложения, подключение роутера и стилей
        ├── App.vue           # корневой layout: Sidebar + Header + router-view + ToastContainer
        ├── style.css         # Tailwind-импорт, кастомная тема, анимации
        ├── router/index.js   # объявление маршрутов
        ├── api/              # API-клиент и модули по сущностям
        │   ├── client.js     # fetch-обёртка
        │   ├── strats.js
        │   ├── categories.js
        │   ├── operators.js
        │   ├── maps.js
        │   ├── bombsites.js
        │   └── submissions.js
        ├── views/            # страницы, привязанные к маршрутам
        │   ├── DashboardView.vue
        │   ├── PendingSubmissionsView.vue
        │   ├── StratsView.vue
        │   ├── StratDetailView.vue
        │   ├── CategoriesView.vue
        │   ├── OperatorsView.vue
        │   └── MapsView.vue
        ├── components/       # переиспользуемые компоненты
        │   ├── Sidebar.vue
        │   ├── Header.vue
        │   ├── ToastContainer.vue
        │   ├── SideBadge.vue
        │   ├── StatusBadge.vue
        │   ├── StratFormModal.vue
        │   ├── CategoryFormModal.vue
        │   ├── CategoryStratsModal.vue
        │   ├── OperatorFormModal.vue
        │   ├── MapFormModal.vue
        │   ├── SubmissionDetailSlideOver.vue
        │   ├── VideoPlayer.vue
        │   └── PlaceholderPage.vue
        ├── composables/
        │   └── useToast.js
        └── assets/           # изображения и иконки
```

## Команды сборки и запуска

Все команды выполняются из директории `admin-panel/`:

```bash
# Установка зависимостей
npm install

# Dev-сервер (по умолчанию http://localhost:5173)
npm run dev

# Production-сборка; результат попадает в admin-panel/dist/
npm run build

# Локальный просмотр production-сборки
npm run preview
```

Проверка перед коммитом — минимум `npm run build` без ошибок.

### Ручной запуск в связке с бэкендом

Если нужно тестировать функционал end-to-end:

```bash
# Бэкенд (в отдельном терминале)
cd /c/prog/Mapify/Back/MapifyBackend
dotnet run --project MapifyBackend/MapifyBackend.csproj --urls "http://localhost:5000"

# Фронтенд
cd /c/prog/Mapify/Front/Admin-panel/admin-panel
npm run dev
```

Фронтенд по умолчанию ходит на `http://localhost:5000/`. Базовый URL можно переопределить через переменную окружения `VITE_API_BASE_URL`.

## Архитектура приложения

### Роутинг

Файл: `admin-panel/src/router/index.js`.

| Путь | Компонент | Назначение |
|------|-----------|------------|
| `/` | redirect → `/dashboard` | |
| `/dashboard` | `DashboardView` | сводка статистики и recent activity |
| `/pending` | `PendingSubmissionsView` | модерация заявок на стратки/категории |
| `/strats` | `StratsView` | список страток, создание/редактирование/удаление |
| `/strats/:id` | `StratDetailView` | детальная карточка стратки |
| `/categories` | `CategoriesView` | управление категориями |
| `/operators` | `OperatorsView` | full operator CRUD |
| `/maps` | `MapsView` | управление картами и бомбсайтами |

### API-клиент

Файл: `admin-panel/src/api/client.js`.

- Базовый URL: `import.meta.env.VITE_API_BASE_URL || 'http://localhost:5000/'`.
- На **каждый** запрос добавляется заголовок `X-Api-Key` со значением `import.meta.env.VITE_API_KEY || 'mapify-dev-admin-key'` (образец — в `.env.example`; реальный `.env` в .gitignore). Vite подхватывает `VITE_*` только при старте dev-сервера/сборке — после смены ключа нужен перезапуск.
- Экспортируются функции `get`, `post`, `put`, `patch`, `del`.
- Каждая функция:
  - собирает полный URL с trailing slash у базы;
  - добавляет заголовки `Accept: application/json` и, для mutating-запросов, `Content-Type: application/json`;
  - парсит JSON;
  - при `401` бросает `Error` с подсказкой проверить `VITE_API_KEY`;
  - при прочих `!response.ok` бросает `Error` с текстом из `data.error || data.message || HTTP ${status}`;
  - возвращает `data.data ?? data`.

API-модули (`strats.js`, `categories.js`, `operators.js`, `maps.js`, `bombsites.js`, `submissions.js`) — тонкие обёртки вокруг `client.js`, сгруппированные по предметной области. Добавляй новые вызовы именно туда, а не прямо в компоненты.

### Состояние и уведомления

- `useToast` — глобальный singleton-массив `toasts`, методы `addToast(message, type, duration)` и `removeToast(id)`. Типы: `success`, `error`, `info`.
- В `App.vue` загружаются pending-заявки, формируются уведомления и передаются в `Header`, а счётчик — в `Sidebar`.
- Компоненты views сами загружают свои данные в `onMounted` и хранят их в локальных `ref`.

### Видеоплеер

Компонент `VideoPlayer.vue` определяет платформу по URL и рендерит:

- YouTube — `iframe` с `youtube.com/embed/{id}`;
- TikTok — `iframe` с `tiktok.com/embed/v2/{id}`;
- Instagram — `iframe` с `instagram.com/p/{id}/embed`;
- прямые ссылки на `.mp4/.webm/.ogg/.mov` — нативный `<video>`;
- нераспознанные URL — заглушка со ссылкой.

Используется в `StratDetailView` и `SubmissionDetailSlideOver`.

## Стилевые соглашения

- Тёмная тема, цвета заданы в `admin-panel/src/style.css` через `@theme`:
  - фон `#0B0B0C`, поверхности `#141416`/`#1C1C1F`;
  - акцент/атака `#DC2626`, hover `#EF4444`;
  - защита `#2563EB`;
  - успех `#16A34A`.
- Шрифты: Inter (основной), JetBrains Mono (моноширинный), Rajdhani (заголовки/подписи).
- Классы Tailwind используются инлайново, в том числе с произвольными значениями (`bg-[#0B0B0C]`, `w-[240px]`).
- В `style.css` также определены собственные keyframes и утилиты: `animate-fade-in`, `animate-slide-right`, `animate-toast`, `glow-red`, `table-row-hover`, `skeleton`.
- Иконки — inline SVG из Heroicons ( stroke `currentColor`, `viewBox="0 0 24 24"`).
- Бейджи сторон: `SideBadge` (Attack/Defense); статусов: `StatusBadge` (pending/approved/rejected).

## Правила при работе с кодом

1. **Не используй Pinia/Vuex** без явной договорённости. Текущая архитектура опирается на локальное состояние компонентов и пропсы.
2. **Все HTTP-вызовы** должны идти через `src/api/*.js`, а не напрямую из компонентов.
3. **Новые маршруты** добавляй в `src/router/index.js` и создавай view в `src/views/`.
4. **Уведомления об успехе/ошибке** выводи через `useToast()`.
5. **Стили** добавляй через Tailwind-утилиты; если нужна глобальная тема/анимация — в `src/style.css`.
6. **Компоненты** пиши как SFC с `<script setup>`.
7. **Перед коммитом** запускай `npm run build` в `admin-panel/` и убеждайся, что сборка проходит без ошибок.
8. **Не правь файлы в корне** (`package.json`, `app.js`) для нужд приложения — они не участвуют в сборке.

## Тестирование

- В проекте **не установлен фреймворк для тестирования** и нет автотестов.
- Основная проверка качества — `npm run build`.
- Ручное тестирование требует запущенного бэкенда на `http://localhost:5000`.
- Если понадобится добавить юнит-тесты, логичный выбор для Vite/Vue — `vitest` + `@vue/test-utils`. Добавляй их как `devDependencies` в `admin-panel/package.json`.

## Безопасность

- Приложение не реализует аутентификацию пользователей на клиенте. Единственная защита — API-ключ: `client.js` централизованно добавляет заголовок `X-Api-Key` (значение из `VITE_API_KEY`, fallback — публичный dev-ключ `mapify-dev-admin-key`). Ключ встраивается в JS-бандл, поэтому это защита от случайных изменений, а не от целенаправленного доступа.
- Базовый URL бэкенда вынесен в `VITE_API_BASE_URL`; не хардкоди продакшен-URL в коде.
- `VideoPlayer` встраивает iframe с внешних доменов (YouTube, TikTok, Instagram). При жёстком CSP или production-развёртывании учитывай необходимость разрешить эти источники.
- Никаких секретов (ключи API, пароли) в репозитории нет; не добавляй `.env` с секретами в коммит (он уже в `.gitignore`, образец — `.env.example`).

## Известные ограничения

- Category management uses `PUT /api/categories/{id}` and `DELETE /api/categories/{id}`. The backend allows renaming a used category but returns `409` for a side change or deletion while public strats or pending submissions reference it. The table computes public-strat counts from one `GET /api/strats/summary` request; `CategoryStratsModal.vue` loads a category's public strats on demand through `GET /api/strats/category/{id}`.
- `StratsView.vue` filters the loaded summary by name, side, map, bombsite, category, and operator. The bombsite filter is disabled until a map is selected and resets when the map changes.
- Categories have no `Description` or `CreatedAt` fields, so the table displays only `ID`, `Name`, `Side`, `Strats`, and `Actions`.
- API-модуль `maps.js` покрывает публичный `GET /api/maps`/`GET /api/maps/{id}` и админские `POST/PUT/DELETE /api/admin/maps...`; бомбсайты — отдельный модуль `bombsites.js` (`/api/admin/maps/{mapId}/bombsites...`). Изменения бомбсайтов применяются диффом (create/update/delete по одному вызову) при сохранении карты.
- `/operators` supports full CRUD through `src/api/operators.js` and `OperatorFormModal.vue`. Used operators cannot change side or be deleted (`409`); the server error is shown via toast. Strategy video URLs are checked in `StratFormModal.vue` before the API call, but backend validation remains authoritative. Changing the strategy side clears selected categories and operators so hidden incompatible assignments are not submitted.

## Полезные ссылки

- `admin-panel/SESSION_STATE.md` — актуальное состояние фронтенда/бэкенда и команды для ручного запуска.
- `admin-panel/FIGMA_PROMPT.md` — дизайн-промпт и цветовая палитра.
- Бэкенд и его API описаны в `Back/MapifyBackend/API_DOCUMENTATION.md` и `Back/MapifyBackend/AGENTS.md`.
