-- Explicit ids make the demo seed idempotent without deleting existing user data.
INSERT OR IGNORE INTO strats(id, name, video_url, map_id, description, side)
VALUES (1, 'Cool Ash Rush', 'https://www.youtube.com/watch?v=dQw4w9WgXcQ', 7, 'Full five-man rush through the main door: Ash leads with flashes and the plant goes down before the roamers can rotate back.', 'Attack'),
       (2, 'Thermite breach', 'https://www.youtube.com/watch?v=9bZkp7q19f0', 2, 'Open the garage wall with an exothermic charge, smoke off the site and plant behind the car.', 'Attack'),
       (3, 'Lesion 2f setup', 'https://www.youtube.com/watch?v=aqz-KE-bpKQ', 4, 'Blanket the second floor with Gu mines to slow the push and feed the anchors a steady stream of intel.', 'Defense'),
       (4, 'Nokk Silent Kitchen Push', 'https://www.youtube.com/watch?v=oavMtUWDBTM', 1, 'HEL muffles Nokk''s steps while the rest of the team baits noise on the far side — she walks straight into kitchen unnoticed.', 'Attack'),
       (5, 'Buck Vertical Mayhem', 'https://www.youtube.com/watch?v=ZZ5LpwO-An4', 9, 'Buck opens the floor above site with the Skeleton Key and deletes anchors from below their feet.', 'Attack'),
       (6, 'Thermite Exothermic Execute', 'https://www.youtube.com/watch?v=feA64wXhbjo', 4, 'Hard-breach the garage wall, smoke the plant spot and stick the default plant behind the car.', 'Attack'),
       (7, 'Doc Stim Anchor Clinic', 'https://www.youtube.com/watch?v=dQw4w9WgXcQ', 2, 'Hold the pixel angle, stim teammates through the execute and outlast the retake.', 'Defense'),
       (8, 'Azami Kiba Fortress', 'https://www.youtube.com/watch?v=9bZkp7q19f0', 6, 'Kiba barriers rebuild the site mid-round: block the doorway, force the funnel, win the trade.', 'Defense'),
       (9, 'Lesion Gu Mine Parade', 'https://www.youtube.com/watch?v=oavMtUWDBTM', 15, 'A carpet of Gu mines across the approach routes turns the clock into your sixth teammate.', 'Defense'),
       (10, 'Skopos Double Trouble Hold', 'https://www.youtube.com/watch?v=ZZ5LpwO-An4', 12, 'Swap between shells to hold two angles at once — attackers never know which one is live.', 'Defense');

INSERT OR IGNORE INTO strat_categories(strat_id, category_id)
SELECT r.column1, r.column2
FROM (VALUES
    (1, 1, 'Cool Ash Rush'),
    (2, 3, 'Thermite breach'),
    (3, 5, 'Lesion 2f setup'),
    (4, 1, 'Nokk Silent Kitchen Push'),
    (4, 11, 'Nokk Silent Kitchen Push'),
    (5, 12, 'Buck Vertical Mayhem'),
    (6, 13, 'Thermite Exothermic Execute'),
    (6, 3, 'Thermite Exothermic Execute'),
    (7, 8, 'Doc Stim Anchor Clinic'),
    (7, 14, 'Doc Stim Anchor Clinic'),
    (8, 14, 'Azami Kiba Fortress'),
    (8, 5, 'Azami Kiba Fortress'),
    (9, 6, 'Lesion Gu Mine Parade'),
    (9, 16, 'Lesion Gu Mine Parade'),
    (10, 5, 'Skopos Double Trouble Hold'),
    (10, 14, 'Skopos Double Trouble Hold')
) AS r
JOIN strats s ON s.id = r.column1 AND s.name = r.column3;

INSERT OR IGNORE INTO strat_operators(strat_id, operator_id)
SELECT r.column1, r.column2
FROM (VALUES
    (1, 1, 'Cool Ash Rush'),
    (2, 4, 'Thermite breach'),
    (3, 6, 'Lesion 2f setup'),
    (4, 2, 'Nokk Silent Kitchen Push'),
    (5, 3, 'Buck Vertical Mayhem'),
    (6, 4, 'Thermite Exothermic Execute'),
    (7, 5, 'Doc Stim Anchor Clinic'),
    (8, 7, 'Azami Kiba Fortress'),
    (9, 6, 'Lesion Gu Mine Parade'),
    (10, 8, 'Skopos Double Trouble Hold')
) AS r
JOIN strats s ON s.id = r.column1 AND s.name = r.column3;

INSERT OR IGNORE INTO pending_strat_submissions(id, name, video_url, map_id, description, side)
VALUES (1, 'Nokk silent push', 'https://www.youtube.com/watch?v=dQw4w9WgXcQ', 1, 'Flank with Nokk and catch defenders off guard on Oregon.', 'Attack'),
       (2, 'Buck vertical clear', 'https://www.youtube.com/watch?v=9bZkp7q19f0', 2, 'Use Buck skeleton key to clear out common defender positions from above.', 'Attack'),
       (3, 'Thermite garage breach', 'https://www.youtube.com/watch?v=aqz-KE-bpKQ', 3, 'Open garage wall with Thermite for a fast plant.', 'Attack'),
       (4, 'Doc anchor hold', 'https://www.youtube.com/watch?v=dQw4w9WgXcQ', 4, 'Hold site with Doc and keep teammates alive.', 'Defense'),
       (5, 'Azami barricade setup', 'https://www.youtube.com/watch?v=9bZkp7q19f0', 5, 'Use Azami Kiba barriers to delay attackers on Border.', 'Defense'),
       (6, 'Lesion deep roam', 'https://www.youtube.com/watch?v=dQw4w9WgXcQ', 7, 'Place Gu mines and waste attacker time on Coastline.', 'Defense');

INSERT OR IGNORE INTO pending_strat_submission_categories(submission_id, category_id)
SELECT r.column1, r.column2
FROM (VALUES
    (1, 1, 'Nokk silent push'),
    (2, 4, 'Buck vertical clear'),
    (3, 3, 'Thermite garage breach'),
    (4, 8, 'Doc anchor hold'),
    (5, 5, 'Azami barricade setup'),
    (6, 6, 'Lesion deep roam')
) AS r
JOIN pending_strat_submissions s ON s.id = r.column1 AND s.name = r.column3;

INSERT OR IGNORE INTO pending_strat_submission_operators(submission_id, operator_id)
SELECT r.column1, r.column2
FROM (VALUES
    (1, 2, 'Nokk silent push'),
    (2, 3, 'Buck vertical clear'),
    (3, 4, 'Thermite garage breach'),
    (4, 5, 'Doc anchor hold'),
    (5, 7, 'Azami barricade setup'),
    (6, 6, 'Lesion deep roam')
) AS r
JOIN pending_strat_submissions s ON s.id = r.column1 AND s.name = r.column3;
