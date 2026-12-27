---
title: The Last Myth Star - GDD
tags:
  - gdd
  - index
---

# The Last Myth Star

> **Genre:** Roguelite Auto-Shooter Tower Defense  
> **Target Scope:** Kecil / MVP (1 Stage statis, 15 Wave, 1 Hero Pemanah)

## High Concept
Pemain berperan sebagai pemanah (*archer*) yang berdiri statis di atas tembok kota dan menembak musuh secara otomatis. Keseruan utama terletak pada **timing dan penempatan skill** bergaya anime epik (*Fate/stay night*-inspired) serta **pemilihan kartu upgrade** acak di setiap jeda *wave*.

## Navigasi Dokumen
* [[Player-and-Wall|Player (Archer) & Tembok Kota]] — Atribut dasar, DPS awal, dan status pertahanan tembok.
* [[Skills-and-Ultimate|Skill Aktif & Ultimate]] — Daftar 3 skill aktif dan 1 ultimate beserta peran taktisnya.
* [[Enemies-and-Boss|Enemy Reguler, Elite, & Boss]] — Statistik musuh, *armor*, *speed*, dan perilaku khusus.
* [[Wave-Scaling|Wave Scaling & Spawner (1-15)]] — Rumus skala kesulitan serta komposisi musuh tiap *wave*.
* [[Upgrade-Cards|Upgrade Cards]] — Daftar kartu upgrade stat, skill, dan pertahanan tembok.

## Core Game Flow
```mermaid
flowchart TD
    A([Start]) --> B[Player diposisikan di tembok kota]
    B --> C[Enemy wave berlangsung & menyerang tembok]
    C --> D[Player auto-attack & aktifkan skill/ultimate]
    D --> E{Apakah HP Tembok = 0?}
    E -- Ya --> F[Game Over]
    F --> Z([End])
    E -- Tidak --> G{Semua musuh di wave kalah?}
    G -- Tidak --> C
    G -- Ya --> H{Apakah Wave 15 / Boss Wave?}
    H -- Ya --> I([Victory / End])
    H -- Tidak --> J[Pilih 1 dari 3 kartu upgrade skill]
    J --> C