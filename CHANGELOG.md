# Changelog

## Unreleased

## 2.5.1 - 2026-08-12

### Changed

- Apply automatic priority changes incrementally instead of invalidating every
  affected duplicant's chore selection in a single simulation frame.

## 2.5.0 - 2026-08-03

### Added

- Added a private Workshop self-updater that bypasses ONI's stale legacy cache,
  validates the downloaded package, preserves `config.json`, and schedules the
  replacement safely for the next restart.

## 2.4.3 - 2026-08-03

### Fixed

- Keep a scarce skill green for the clicked Printing Pod even when another
  asteroid has a lower absolute count for the same skill.

## 2.4.2 - 2026-08-02

### Fixed

- Replaced the Printing Pod's internal world path with a short recommendation
  for the current asteroid.
- Use ONI's visible asteroid names when indicating where yellow skills are
  more useful.
