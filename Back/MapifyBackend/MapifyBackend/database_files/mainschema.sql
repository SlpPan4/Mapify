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

CREATE TABLE IF NOT EXISTS strats (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL,
    video_url TEXT NOT NULL,
    map_id INT NOT NULL,
    description TEXT,
    bombsite_id INT NULL,
    side TEXT NULL CHECK(side IN ('Attack', 'Defense')),
    FOREIGN KEY (map_id) REFERENCES maps(id),
    FOREIGN KEY (bombsite_id) REFERENCES bombsites(id)
);

CREATE TABLE IF NOT EXISTS operators (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL UNIQUE,
    side TEXT CHECK(side IN ('Attack', 'Defense'))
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
