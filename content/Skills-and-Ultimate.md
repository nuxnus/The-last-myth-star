---
title: Skills & Ultimate
tags:
  - entity
  - skill
---

Kembali ke [[index|Halaman Utama]] | Terkait: [[Player-and-Wall|Player & Tembok Kota]].

## Sistem Slot Skill (MVP)
Di awal *stage* (sebelum Wave 1), pemain memilih **1 dari 3 Active Skill** yang tersedia. Skill tersebut akan dipakai secara permanen hingga *stage* berakhir (Wave 15 / Game Over) dan terus diperkuat melalui kartu *upgrade* di tiap jeda *wave*.

* **Slot 1 — Active Skill (Pilihan 1 dari 3):** *Rain of Blades*, *Binding Chains*, atau *Broken Phantasm*.
* **Slot 2 — Ultimate (Tetap):** *Reality Marble*.

> **Resource:** Menggunakan **Cooldown murni (detik)** agar UI dan struktur sistem tetap ringan.

## Pilihan Active Skill (Pilih 1 di Awal Stage)

| Nama Skill | Archetype | Cooldown | Durasi / Area | Damage / Efek Utama | Peran Taktis |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Rain of Blades** | AoE / Control | `12 detik` | `3 detik` / Radius sedang | `12 DMG` tiap `0.3 dtk` (Total `~120 DMG`/musuh jika diam di area) + *Slow* `20%`. | Pembersih gerombolan (*Swarm*) dan cicil HP massal. |
| **Binding Chains** | Crowd Control | `14 detik` | `2.5 detik` / Musuh terdepan + area kecil | `25 DMG` awal + **Root/Ikat** (musuh tidak bisa jalan & menyerang). | Penyelamat darurat saat musuh sudah mepet tembok & menghentikan Elite/Boss sementara. |
| **Broken Phantasm** | Single-Target / Burst | `10 detik` | Instan (*Next Shot*) / Ledakan kecil | `140 DMG` utama (Abaikan `50% Armor`) + `50 DMG` *splash* sekitar. | Spesialis penghancur **Shielded/Brute** dan **Elite 1** (lihat [[Enemies-and-Boss|Enemies & Boss]]). |

## Ultimate Skill (Tetap)

| Nama Skill | Kategori | Cooldown | Durasi / Area | Efek Utama | Peran Taktis |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Reality Marble** | Ultimate | `45 detik` | `8 detik` / Global | *Attack Speed* **+100%**, setiap *auto-attack* menembakkan **2 panah tambahan** (total 3 panah/tembak), *Cooldown* skill aktif berjalan `1.5×` lebih cepat. | Tombol pembalik keadaan (*panic button* / *burst phase*) untuk Wave padat, Elite, dan Boss. |

## Alur Pemilihan & Upgrade Skill
```mermaid
flowchart LR
    A[Mulai Stage] --> B{Pilih 1 dari 3<br/>Active Skill}
    B --> C[Rain of Blades]
    B --> D[Binding Chains]
    B --> E[Broken Phantasm]
    C & D & E --> F[Dipakai + Ultimate<br/>Reality Marble]
    F --> G[Wave Selesai: Upgrade<br/>Active Skill / Stat / Wall]
    G --> H{Wave 15?}
    H -- Belum --> F
    H -- Ya --> I([Stage Clear])