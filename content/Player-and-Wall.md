title: Player & Tembok Kota
tags:
  - entity
  - player
---

Kembali ke [[index|Halaman Utama]].

## Statistik Dasar Player (Archer) & Tembok Kota

| Atribut | Nilai Awal (Base) | Keterangan / Fungsi Mekanik |
| :--- | :--- | :--- |
| **Base ATK** | `15` | *Damage* per anak panah *auto-attack*. |
| **Attack Speed** | `1.2` / detik | 1 panah setiap ~0.83 detik. Cukup cepat agar terasa responsif, tapi masih memberi ruang bagi skill. |
| **Attack Range** | `100%` Arena | Menjangkau seluruh jalur dari atas layar hingga depan tembok. |
| **Crit Chance / DMG** | `5%` / `150%` | Memberi variasi kepuasan kecil saat *auto-attack*. |
| **Max HP Tembok** | `500` | Bisa diperbaiki/ditambah lewat kartu *Fortified Masonry* (+25% heal, +15% Max HP). |
| **Wall Armor** | `0` | *Damage* musuh masuk utuh agar pemain selalu waspada jika musuh sudah menempel. |

> **Baseline DPS Awal Player:** `15 × 1.2 = 18 DPS` (belum termasuk [[Skills-and-Ultimate|skill]] & kartu *upgrade*).

## Hubungan Entitas
```mermaid
flowchart LR
    P[Player] --> S[Status]
    S --> W[Tembok Kota: 500 HP]
    S --> SK[Skill & Ultimate]
    S --> ATK[Auto-Attack: 18 DPS]