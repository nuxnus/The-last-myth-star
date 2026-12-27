---
title: Upgrade Cards
tags:
  - entity
  - upgrade
---

Kembali ke [[index|Halaman Utama]] | Terkait: [[Player-and-Wall|Player & Tembok Kota]], [[Skills-and-Ultimate|Skills & Ultimate]].

## Sistem Kartu Upgrade (MVP)
Setiap kali satu *wave* selesai (kecuali Wave 15), permainan berhenti sejenak dan menampilkan **3 kartu upgrade acak**. Kartu dengan *tag* **Khusus Skill** hanya akan muncul jika sesuai dengan *Active Skill* yang dipilih pemain di awal *stage*.

## 1. Kategori: Player Stat (Universal)

| Nama Kartu | Rarity | Efek Utama | Peran / Sinergi |
| :--- | :--- | :--- | :--- |
| **Sharpened Arrowheads** | Common | **+5 Base ATK** pada *auto-attack*. | Meningkatkan DPS konsisten untuk semua *build*. |
| **Swift Draw** | Common | **+15% Attack Speed**. | Mempercepat tempo tembakan; sangat terasa saat dikombinasikan dengan *Reality Marble*. |
| **Eagle Eye** | Rare | **+10% Crit Chance** & **+25% Crit DMG**. | Memberi lonjakan *damage* acak untuk membantu menjatuhkan musuh *Ranged* atau *Brute* lebih cepat. |

## 2. Kategori: Active Skill (Terfilter Sesuai Skill Pilihan)

| Nama Kartu | Skill Target | Rarity | Efek Utama |
| :--- | :--- | :--- | :--- |
| **Tempest of Steel** | *Rain of Blades* | Rare | **+4 DMG per tick** dan **+15% Radius** area hujan pedang. |
| **Frostbound Blades** | *Rain of Blades* | Common | Memperkuat efek *Slow* menjadi **35%** dan menambah durasi **+0.5 detik**. |
| **Ironclad Shackles** | *Binding Chains* | Rare | Durasi *Root/Ikat* bertambah **+1.0 detik** dan **+20 DMG** awal. |
| **Rapid Snare** | *Binding Chains* | Common | Mengurangi *Cooldown* **-2 detik** (dari 14s ke 12s) dan memperluas sedikit area ikat. |
| **Armor Shatter** | *Broken Phantasm* | Epic | **+60 DMG utama** dan menaikkan *Armor Penetration* menjadi **75%**. |
| **Volatile Core** | *Broken Phantasm* | Rare | **+35 Splash DMG** dan mengurangi *Cooldown* **-1.5 detik**. |

## 3. Kategori: Wall Defense (Universal)

| Nama Kartu | Rarity | Efek Utama | Peran / Kapan Diambil |
| :--- | :--- | :--- | :--- |
| **Fortified Masonry** | Common | **+15% Max HP Tembok** dan langsung **Heal 25% HP**. | Penyelamat krusial setelah *Wave* padat atau sebelum *Wave 5/10/15*. |
| **Field Repair** | Common | **Heal 40% HP Tembok** (tanpa menaikkan Max HP). | Pilihan aman saat HP tembok sudah menipis tapi DPS dirasa cukup. |

## Alur Seleksi Kartu
```mermaid
flowchart LR
    W[Wave Selesai] --> F[Filter Kartu Valid<br/>sesuai Active Skill]
    F --> R[Acak 3 Kartu Unik]
    R --> U[Pemain Pilih 1 Kartu]
    U --> A[Terapkan ke Player / Skill / Wall]
    A --> N[Lanjut ke Wave Berikutnya]