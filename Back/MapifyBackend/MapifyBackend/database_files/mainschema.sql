PRAGMA FOREIGN_KEYS = ON;

CREATE TABLE IF NOT EXISTS schema_migrations (
    version INTEGER PRIMARY KEY,
    name TEXT NOT NULL,
    applied_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS maps (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL UNIQUE
);

CREATE TABLE IF NOT EXISTS bombsites (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    map_id INT NOT NULL,
    name TEXT NOT NULL,
    UNIQUE(map_id, name),
    FOREIGN KEY (map_id) REFERENCES maps(id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS media_assets (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    asset_key TEXT NOT NULL UNIQUE,
    kind TEXT NOT NULL CHECK(kind IN ('map_layout', 'operator_icon', 'gadget_icon', 'shared_icon')),
    origin TEXT NOT NULL CHECK(origin IN ('repository_default', 'admin_upload')),
    storage_key TEXT NOT NULL UNIQUE,
    original_filename TEXT NOT NULL,
    content_type TEXT NOT NULL,
    byte_size INTEGER NOT NULL,
    width INTEGER NOT NULL,
    height INTEGER NOT NULL,
    source_url TEXT NULL,
    created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS strats (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL,
    video_url TEXT NOT NULL,
    map_id INT NOT NULL,
    description TEXT,
    bombsite_id INT NULL,
    side TEXT NULL CHECK(side IN ('Attack', 'Defense')),
    sketch_json TEXT NULL,
    start_sec REAL NULL,
    end_sec REAL NULL,
    FOREIGN KEY (map_id) REFERENCES maps(id),
    FOREIGN KEY (bombsite_id) REFERENCES bombsites(id)
);

CREATE TABLE IF NOT EXISTS operators (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL UNIQUE,
    side TEXT CHECK(side IN ('Attack', 'Defense')),
    icon_asset_id INTEGER NULL REFERENCES media_assets(id) ON DELETE RESTRICT,
    gadget_asset_id INTEGER NULL REFERENCES media_assets(id) ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS categories (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL UNIQUE,
    side TEXT CHECK(side IN ('Attack', 'Defense'))
);

CREATE TABLE IF NOT EXISTS strat_categories (
    strat_id INT NOT NULL,
    category_id INT NOT NULL,
    PRIMARY KEY (strat_id, category_id),
    FOREIGN KEY (strat_id) REFERENCES strats(id) ON DELETE CASCADE,
    FOREIGN KEY (category_id) REFERENCES categories(id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS strat_operators (
    strat_id INT NOT NULL,
    operator_id INT NOT NULL,
    PRIMARY KEY (strat_id, operator_id),
    FOREIGN KEY (strat_id) REFERENCES strats(id) ON DELETE CASCADE,
    FOREIGN KEY (operator_id) REFERENCES operators(id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS pending_category_submissions (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL,
    side TEXT NOT NULL CHECK(side IN ('Attack', 'Defense')),
    submitted_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS pending_strat_submissions (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL,
    video_url TEXT NOT NULL,
    map_id INT NOT NULL,
    description TEXT,
    bombsite_id INT NULL,
    side TEXT NULL CHECK(side IN ('Attack', 'Defense')),
    sketch_json TEXT NULL,
    start_sec REAL NULL,
    end_sec REAL NULL,
    submitted_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (map_id) REFERENCES maps(id),
    FOREIGN KEY (bombsite_id) REFERENCES bombsites(id)
);

CREATE TABLE IF NOT EXISTS pending_strat_submission_categories (
    submission_id INT NOT NULL,
    category_id INT NOT NULL,
    PRIMARY KEY (submission_id, category_id),
    FOREIGN KEY (submission_id) REFERENCES pending_strat_submissions(id) ON DELETE CASCADE,
    FOREIGN KEY (category_id) REFERENCES categories(id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS pending_strat_submission_operators (
    submission_id INT NOT NULL,
    operator_id INT NOT NULL,
    PRIMARY KEY (submission_id, operator_id),
    FOREIGN KEY (submission_id) REFERENCES pending_strat_submissions(id) ON DELETE CASCADE,
    FOREIGN KEY (operator_id) REFERENCES operators(id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS map_layouts (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    map_id INTEGER NOT NULL,
    version INTEGER NOT NULL CHECK(version > 0),
    asset_id INTEGER NOT NULL,
    width INTEGER NOT NULL CHECK(width > 0),
    height INTEGER NOT NULL CHECK(height > 0),
    is_active INTEGER NOT NULL DEFAULT 0 CHECK(is_active IN (0, 1)),
    created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE(map_id, version),
    FOREIGN KEY (map_id) REFERENCES maps(id),
    FOREIGN KEY (asset_id) REFERENCES media_assets(id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_map_layouts_one_active
    ON map_layouts(map_id) WHERE is_active = 1;
