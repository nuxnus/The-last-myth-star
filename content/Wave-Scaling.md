title: Wave Scaling (1-15)
tags:
  - balancing
  - wave
---

Kembali ke [[index|Halaman Utama]] | Terkait: [[Enemies-and-Boss|Enemies & Boss]] & [[Player-and-Wall|Player & Tembok Kota]].

## Rumus Skala Kesulitan Wave
* **Rumus Skala HP Wave:** `Base HP × (1 + (Wave - 1) × 0.10)` *(naik +10% per wave)*
* **Rumus Skala ATK Wave:** `Base ATK × (1 + (Wave - 1) × 0.06)` *(naik +6% per wave)*

## Struktur Komposisi Wave 1–15

| Wave | Total Musuh | Interval Spawn | Komposisi Musuh Utama | Target Pengalaman / Tekanan |
| :--- | :--- | :--- | :--- | :--- |
| **1** | `6` | `2.2 dtk` | 6× Grunt | Pemanasan & pengenalan *auto-attack*. |
| **2** | `10` | `1.8 dtk` | 6× Grunt, 4× Swarm | Pengenalan musuh cepat (*Swarm*). |
| **3** | `12` | `1.6 dtk` | 6× Grunt, 6× Swarm | Pemain mulai merasakan manfaat *Rain of Blades*. |
| **4** | `12` | `1.8 dtk` | 6× Grunt, 4× Swarm, 2× Shielded | Pengenalan musuh ber-*armor* (*Broken Phantasm*). |
| **5** | `9` | `2.5 dtk` | **1× Elite: Iron Vanguard** + 8× Grunt | **Ujian 1 (DPS & Burst Check).** |
| **6** | `16` | `1.5 dtk` | 6× Grunt, 6× Swarm, 2× Shielded, 2× Ranged | Mulai muncul musuh jarak jauh (*Ranged*). |
| **7** | `18` | `1.4 dtk` | 4× Grunt, 8× Swarm, 3× Shielded, 3× Ranged | Tekanan tempo meningkat. |
| **8** | `20` | `1.3 dtk` | 8× Swarm, 6× Shielded, 6× Ranged | Menguji prioritas skill (CC vs AoE vs Burst). |
| **9** | `24` | `1.2 dtk` | 10× Swarm, 7× Shielded, 7× Ranged | Pemanasan sebelum Elite kedua. |
| **10** | `15` | `2.0 dtk` | **1× Elite: Shadow Commander** + 10× Swarm + 4× Ranged | **Ujian 2 (AoE & Crowd Control Check).** |
| **11–12** | `26–30` | `1.1 dtk` | Kombinasi padat semua musuh reguler | Pemain harus mengandalkan sinergi kartu *upgrade*. |
| **13–14** | `34–38` | `0.95 dtk` | Gelombang sangat rapat + banyak *Shielded* & *Ranged* | Puncak tekanan sebelum Boss. |
| **15** | `Boss + 8` | `3.0 dtk` | **1× Boss: Fallen Colossus** + 4× Shielded + 4× Ranged | **Klimaks Akhir (Uji semua skill & Ultimate).** |

## Pacing Eskalasi
```mermaid
flowchart LR
    W1[Wave 1-4<br/>Adaptasi] --> W5[Wave 5<br/>Elite 1: Iron Vanguard]
    W5 --> W6[Wave 6-9<br/>Eskalasi + Ranged]
    W6 --> W10[Wave 10<br/>Elite 2: Shadow Commander]
    W10 --> W11[Wave 11-14<br/>Puncak Tekanan]
    W11 --> W15[Wave 15<br/>Boss: Fallen Colossus]