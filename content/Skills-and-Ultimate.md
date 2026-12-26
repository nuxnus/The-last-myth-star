title: Skills & Ultimate
tags:
  - entity
  - skill
---

Kembali ke [[index|Halaman Utama]] | Terkait: [[Player-and-Wall|Player & Tembok Kota]].

## Daftar Skill Aktif & Ultimate
*Resource* menggunakan **Cooldown murni (detik)** agar UI dan struktur sistem tetap ringan.

| Nama Skill | Kategori | Cooldown | Durasi / Area | Damage / Efek Utama | Peran Taktis |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Rain of Blades** | Active 1 (AoE) | `12 detik` | `3 detik` / Radius sedang | `12 DMG` tiap `0.3 dtk` (Total `~120 DMG`/musuh jika diam di area) + *Slow* `20%`. | Pembersih gerombolan (*Swarm*) dan cicil HP massal. |
| **Binding Chains** | Active 2 (CC) | `14 detik` | `2.5 detik` / Musuh terdepan + area kecil | `25 DMG` awal + **Root/Ikat** (musuh tidak bisa jalan & menyerang). | Penyelamat darurat saat musuh sudah mepet tembok, atau pembuka kombo *Rain of Blades*. |
| **Broken Phantasm** | Active 3 (Burst) | `10 detik` | Instan (*Next Shot*) / Ledakan kecil | `140 DMG` utama (Abaikan `50% Armor`) + `50 DMG` *splash* sekitar. | Spesialis penghancur **Shielded/Brute** dan **Elite 1** (lihat [[Enemies-and-Boss|Enemies & Boss]]). |
| **Reality Marble** | Ultimate | `45 detik` | `8 detik` / Global | *Attack Speed* **+100%**, setiap *auto-attack* menembakkan **2 panah tambahan** (total 3 panah/tembak), *Cooldown* skill aktif berjalan `1.5×` lebih cepat. | Tombol pembalik keadaan (*panic button* / *burst phase*) untuk Wave padat, Elite, dan Boss. |

## Rekomendasi Kombo Skill
```mermaid
flowchart LR
    A[Binding Chains<br/>Root 2.5 dtk] --> B[Rain of Blades<br/>AoE + Slow 20%]
    B --> C[Broken Phantasm<br/>Burst Tembus Armor]
    D[Reality Marble<br/>Ultimate Buff] -.->|Cooldown 1.5x lebih cepat| A