import { PrismaPg } from "@prisma/adapter-pg";
import { GameStatus, PlatformType, PrismaClient } from "../backend/src/generated/prisma/client.js";

const prisma = new PrismaClient({
  adapter: new PrismaPg(
    process.env.DATABASE_URL ?? "postgresql://infinity:infinity@127.0.0.1:5432/infinity_games",
  ),
});

const ROLE_KEYS = ["USER", "DEVELOPER", "ADMIN", "SUPER_ADMIN"] as const;

const PERMISSIONS = [
  { key: "games.read", description: "View catalog games" },
  { key: "games.write", description: "Create or update games" },
  { key: "orders.read", description: "View orders" },
  { key: "users.read", description: "View users" },
  { key: "admin.audit.read", description: "View admin audit logs" },
] as const;

type SeedGame = {
  slug: string;
  title: string;
  shortDescription: string;
  description: string;
  price: string;
  originalPrice?: string;
  isFree?: boolean;
  isFeatured?: boolean;
  isTrending?: boolean;
  isTop?: boolean;
  releaseDate: string;
  coverImage: string;
  developer: string;
  publisher: string;
  genres: string[];
  categories: string[];
  platforms: PlatformType[];
  version: string;
};

const GAMES: SeedGame[] = [
  {
    slug: "infinity-racer",
    title: "Infinity Racer",
    shortDescription: "Race the loop. Break the limit.",
    description:
      "Infinity Racer is an original anti-gravity racing game set on a living figure-eight track that rewrites itself mid-lap. Tune your craft, master slipstream gates, and chase ghost times across orbital circuits. This is a fictional Infinity Games original.",
    price: "29.99",
    isFeatured: true,
    isTrending: true,
    isTop: true,
    releaseDate: "2025-11-12",
    coverImage: "/games/infinity-racer.jpg",
    developer: "Loopline Studios",
    publisher: "Aether Atlas",
    genres: ["Racing", "Action"],
    categories: ["Featured", "Competitive"],
    platforms: [PlatformType.WINDOWS, PlatformType.LINUX],
    version: "1.2.0",
  },
  {
    slug: "shadow-protocol",
    title: "Shadow Protocol",
    shortDescription: "Infiltrate. Vanish. Rewrite the night.",
    description:
      "Shadow Protocol is a fictional stealth-action campaign about a courier who never officially existed. Rain-slick rooftops, silent takedowns, and branching intel paths. No known franchise characters appear in this original Infinity Games title.",
    price: "39.99",
    isFeatured: true,
    isTrending: true,
    releaseDate: "2025-08-22",
    coverImage: "/games/shadow-protocol.jpg",
    developer: "Umbral North",
    publisher: "Aether Atlas",
    genres: ["Stealth", "Action"],
    categories: ["Story", "Featured"],
    platforms: [PlatformType.WINDOWS],
    version: "1.0.4",
  },
  {
    slug: "neon-frontier",
    title: "Neon Frontier",
    shortDescription: "A space-western odyssey on a neon desert world.",
    description:
      "Neon Frontier is an original sci-fi adventure. Ride a solar skiff across crystal dunes, bargain with caravan AIs, and chart the Twin Moons. Built as a demo catalog title for Infinity Games — entirely fictional.",
    price: "24.99",
    isFeatured: true,
    isTrending: false,
    releaseDate: "2026-03-04",
    coverImage: "/games/neon-frontier.jpg",
    developer: "Horizon Vale",
    publisher: "Northwind Interactive",
    genres: ["Adventure", "Sci-Fi"],
    categories: ["Story", "New Releases"],
    platforms: [PlatformType.WINDOWS, PlatformType.MACOS, PlatformType.LINUX],
    version: "1.1.0",
  },
  {
    slug: "cyber-arena",
    title: "Cyber Arena",
    shortDescription: "Hex-grid duels. Instant legend status.",
    description:
      "Cyber Arena is a fictional PvP arena fighter with holographic stages and modular loadouts. Queue 1v1 or 3v3, climb the Aether Ladder, and never reuse a licensed property — this world is original to Infinity Games.",
    price: "19.99",
    isTrending: true,
    isTop: true,
    releaseDate: "2025-06-18",
    coverImage: "/games/cyber-arena.jpg",
    developer: "Pulse Circuit",
    publisher: "Aether Atlas",
    genres: ["Action", "Competitive"],
    categories: ["Competitive", "Multiplayer"],
    platforms: [PlatformType.WINDOWS],
    version: "2.0.1",
  },
  {
    slug: "kingdoms-beyond",
    title: "Kingdoms Beyond",
    shortDescription: "Sky islands. Living thrones. Your dynasty.",
    description:
      "Kingdoms Beyond is an original strategy-RPG of floating continents, treaty magic, and dynastic choices. Raise banners, forge alliances, and defend the dusk bridges. A fictional Infinity Games catalog title.",
    price: "49.99",
    isFeatured: true,
    isTop: true,
    releaseDate: "2025-04-02",
    coverImage: "/games/kingdoms-beyond.jpg",
    developer: "Gilded Compass",
    publisher: "Northwind Interactive",
    genres: ["Strategy", "RPG"],
    categories: ["Story", "Featured"],
    platforms: [PlatformType.WINDOWS, PlatformType.MACOS],
    version: "1.4.2",
  },
  {
    slug: "drift-legends",
    title: "Drift Legends",
    shortDescription: "Night roads. Perfect angle. Pure fiction.",
    description:
      "Drift Legends is an original mountain-pass drifting game with handmade courses and fictional vehicles. No licensed cars, no licensed tracks — just tire smoke, rain, and the next apex.",
    price: "14.99",
    originalPrice: "29.99",
    isTrending: true,
    releaseDate: "2024-12-09",
    coverImage: "/games/drift-legends.jpg",
    developer: "Loopline Studios",
    publisher: "Aether Atlas",
    genres: ["Racing"],
    categories: ["Deals", "Casual"],
    platforms: [PlatformType.WINDOWS, PlatformType.LINUX],
    version: "1.3.0",
  },
  {
    slug: "aurora-drift",
    title: "Aurora Drift",
    shortDescription: "Free ice-craft racing under the northern lights.",
    description:
      "Aurora Drift is a free-to-play fictional ice-racing demo. Glide solar sleds across frozen fjords while the aurora rewrites the racing line. Created as original Infinity Games catalog content.",
    price: "0.00",
    isFree: true,
    isTrending: true,
    releaseDate: "2026-01-20",
    coverImage: "/games/aurora-drift.jpg",
    developer: "Horizon Vale",
    publisher: "Aether Atlas",
    genres: ["Racing", "Casual"],
    categories: ["Free Games", "Casual"],
    platforms: [PlatformType.WINDOWS, PlatformType.MACOS, PlatformType.LINUX],
    version: "0.9.5",
  },
  {
    slug: "echoes-of-aether",
    title: "Echoes of Aether",
    shortDescription: "Ruins that remember every footstep.",
    description:
      "Echoes of Aether is an original narrative RPG. Explore floating ruins, restore aether rivers, and decide which memories the world is allowed to keep. Entirely fictional.",
    price: "34.99",
    isFeatured: true,
    releaseDate: "2026-05-15",
    coverImage: "/games/echoes-of-aether.jpg",
    developer: "Umbral North",
    publisher: "Northwind Interactive",
    genres: ["RPG", "Adventure"],
    categories: ["Story", "New Releases"],
    platforms: [PlatformType.WINDOWS, PlatformType.MACOS],
    version: "1.0.0",
  },
  {
    slug: "voidwalkers",
    title: "Voidwalkers",
    shortDescription: "Walk the broken rings of a dead star.",
    description:
      "Voidwalkers is an original cosmic action-adventure. Three wanderers traverse shattered planet rings, harvesting starlight and rewriting gravity wells. A fictional Infinity Games title.",
    price: "44.99",
    isTop: true,
    isTrending: true,
    releaseDate: "2025-09-30",
    coverImage: "/games/voidwalkers.jpg",
    developer: "Pulse Circuit",
    publisher: "Aether Atlas",
    genres: ["Action", "Sci-Fi"],
    categories: ["Story", "Featured"],
    platforms: [PlatformType.WINDOWS],
    version: "1.1.3",
  },
  {
    slug: "pixel-siege",
    title: "Pixel Siege",
    shortDescription: "A free fortress-defense sketchbook come alive.",
    description:
      "Pixel Siege is a free original strategy defense game with chunky illustrated forts, glowing shields, and playful siege engines. No copyrighted sprites — this art is unique to Infinity Games.",
    price: "0.00",
    isFree: true,
    releaseDate: "2025-02-11",
    coverImage: "/games/pixel-siege.jpg",
    developer: "Gilded Compass",
    publisher: "Northwind Interactive",
    genres: ["Strategy", "Casual"],
    categories: ["Free Games", "Casual"],
    platforms: [PlatformType.WINDOWS, PlatformType.MACOS, PlatformType.LINUX],
    version: "1.0.8",
  },
  {
    slug: "solar-tactics",
    title: "Solar Tactics",
    shortDescription: "Command the orbits. Spend the sun wisely.",
    description:
      "Solar Tactics is a fictional turn-based strategy game of orbital control. Move fleets along gold rings, eclipse opponents, and negotiate solar treaties. Demo catalog content for Infinity Games.",
    price: "19.99",
    originalPrice: "34.99",
    isTop: false,
    releaseDate: "2025-01-17",
    coverImage: "/games/solar-tactics.svg",
    developer: "Gilded Compass",
    publisher: "Aether Atlas",
    genres: ["Strategy", "Sci-Fi"],
    categories: ["Deals", "Competitive"],
    platforms: [PlatformType.WINDOWS, PlatformType.LINUX],
    version: "1.2.5",
  },
  {
    slug: "mythic-forge",
    title: "Mythic Forge",
    shortDescription: "Hammer legends out of living metal.",
    description:
      "Mythic Forge is an original crafting-RPG. Tend a mountain forge, bargain with storm spirits, and shape mythical companions from molten gold. A fictional Infinity Games exclusive for this demo catalog.",
    price: "59.99",
    isTop: true,
    isFeatured: true,
    releaseDate: "2024-10-31",
    coverImage: "/games/mythic-forge.svg",
    developer: "Umbral North",
    publisher: "Northwind Interactive",
    genres: ["RPG", "Adventure"],
    categories: ["Story", "Featured"],
    platforms: [PlatformType.WINDOWS, PlatformType.MACOS],
    version: "1.6.0",
  },
];

function slugify(value: string): string {
  return value
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/(^-|-$)/g, "");
}

async function upsertNamed(name: string) {
  const slug = slugify(name);
  return { name, slug };
}

async function main() {
  for (const name of ROLE_KEYS) {
    await prisma.role.upsert({
      where: { name },
      update: {},
      create: { name, description: `${name} role` },
    });
  }

  for (const permission of PERMISSIONS) {
    await prisma.permission.upsert({
      where: { key: permission.key },
      update: { description: permission.description },
      create: permission,
    });
  }

  const adminRole = await prisma.role.findUniqueOrThrow({ where: { name: "ADMIN" } });
  const permissions = await prisma.permission.findMany();
  for (const permission of permissions) {
    await prisma.rolePermission.upsert({
      where: {
        roleId_permissionId: { roleId: adminRole.id, permissionId: permission.id },
      },
      update: {},
      create: { roleId: adminRole.id, permissionId: permission.id },
    });
  }

  for (const game of GAMES) {
    const developerData = await upsertNamed(game.developer);
    const publisherData = await upsertNamed(game.publisher);

    const developer = await prisma.developer.upsert({
      where: { slug: developerData.slug },
      update: { name: developerData.name },
      create: developerData,
    });

    const publisher = await prisma.publisher.upsert({
      where: { slug: publisherData.slug },
      update: { name: publisherData.name },
      create: publisherData,
    });

    const genreRecords = [];
    for (const genreName of game.genres) {
      const data = await upsertNamed(genreName);
      genreRecords.push(
        await prisma.genre.upsert({
          where: { slug: data.slug },
          update: { name: data.name },
          create: data,
        }),
      );
    }

    const categoryRecords = [];
    for (const categoryName of game.categories) {
      const data = await upsertNamed(categoryName);
      categoryRecords.push(
        await prisma.category.upsert({
          where: { slug: data.slug },
          update: { name: data.name },
          create: data,
        }),
      );
    }

    const record = await prisma.game.upsert({
      where: { slug: game.slug },
      update: {
        title: game.title,
        description: game.description,
        shortDescription: game.shortDescription,
        price: game.price,
        originalPrice: game.originalPrice ?? null,
        isFree: Boolean(game.isFree),
        isFeatured: Boolean(game.isFeatured),
        isTrending: Boolean(game.isTrending),
        isTop: Boolean(game.isTop),
        releaseDate: new Date(game.releaseDate),
        status: GameStatus.PUBLISHED,
        coverImage: game.coverImage,
        developerId: developer.id,
        publisherId: publisher.id,
      },
      create: {
        slug: game.slug,
        title: game.title,
        description: game.description,
        shortDescription: game.shortDescription,
        price: game.price,
        originalPrice: game.originalPrice ?? null,
        isFree: Boolean(game.isFree),
        isFeatured: Boolean(game.isFeatured),
        isTrending: Boolean(game.isTrending),
        isTop: Boolean(game.isTop),
        releaseDate: new Date(game.releaseDate),
        status: GameStatus.PUBLISHED,
        coverImage: game.coverImage,
        developerId: developer.id,
        publisherId: publisher.id,
      },
    });

    await prisma.gameImage.deleteMany({ where: { gameId: record.id } });
    await prisma.gameImage.create({
      data: {
        gameId: record.id,
        url: game.coverImage,
        alt: `${game.title} cover art`,
        sortOrder: 0,
      },
    });

    await prisma.gameGenre.deleteMany({ where: { gameId: record.id } });
    await prisma.gameGenre.createMany({
      data: genreRecords.map((genre) => ({ gameId: record.id, genreId: genre.id })),
    });

    await prisma.gameCategory.deleteMany({ where: { gameId: record.id } });
    await prisma.gameCategory.createMany({
      data: categoryRecords.map((category) => ({
        gameId: record.id,
        categoryId: category.id,
      })),
    });

    await prisma.gamePlatform.deleteMany({ where: { gameId: record.id } });
    await prisma.gamePlatform.createMany({
      data: game.platforms.map((platform) => ({ gameId: record.id, platform })),
    });

    const version = await prisma.gameVersion.upsert({
      where: {
        gameId_version: { gameId: record.id, version: game.version },
      },
      update: { changelog: "Demo catalog build for Infinity Games Phase 1." },
      create: {
        gameId: record.id,
        version: game.version,
        changelog: "Demo catalog build for Infinity Games Phase 1.",
      },
    });

    for (const platform of game.platforms) {
      await prisma.gameBuild.upsert({
        where: { versionId_platform: { versionId: version.id, platform } },
        update: { fileKey: `demo/${game.slug}/${platform.toLowerCase()}` },
        create: {
          versionId: version.id,
          platform,
          fileKey: `demo/${game.slug}/${platform.toLowerCase()}`,
          checksum: null,
          sizeBytes: BigInt(0),
        },
      });
    }
  }

  console.log(`Seeded ${GAMES.length} fictional Infinity Games titles.`);
}

main()
  .catch((error) => {
    console.error("Seed failed:", error);
    process.exit(1);
  })
  .finally(async () => {
    await prisma.$disconnect();
  });
