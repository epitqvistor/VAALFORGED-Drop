-- Moves the divination cards of the mod vaalforged-drop to the tier of their price: the tiers of the first file came
-- from NeverSink's filter, which put cheap cards such as The Mayor and Lonely Warrior among the chase cards. Prices are
-- poe.ninja's (league Covens, 2026-12-15; cards it does not list keep their tier, though none above t2): t0 from 1200
-- chaos (about 5 divine), t1 from 240, t2 from 50, t3 from 10, t4 from 1, t5 below. Only the cards that move are here.

UPDATE vaalforged_card_tiers SET tier = 't0' WHERE item_id IN (
    'Metadata/Items/DivinationCards/DivinationCardChokingGuilt',  -- Choking Guilt, t1
    'Metadata/Items/DivinationCards/DivinationCardDesecratedVirtue',  -- Desecrated Virtue, t1
    'Metadata/Items/DivinationCards/DivinationCardDivineJustice',  -- Divine Justice, t1
    'Metadata/Items/DivinationCards/DivinationCardFireOfUnknownOrigin',  -- Fire Of Unknown Origin, t1
    'Metadata/Items/DivinationCards/DivinationCardHistory',  -- History, t1
    'Metadata/Items/DivinationCards/DivinationCardTheReflectionoftheHeart',  -- Reflection of the Heart, t1
    'Metadata/Items/DivinationCards/DivinationCardTheMiracle',  -- The Miracle, t1
    'Metadata/Items/DivinationCards/DivinationCardTheSlumberingBeast'  -- The Slumbering Beast, t1
);

UPDATE vaalforged_card_tiers SET tier = 't1' WHERE item_id IN (
    'Metadata/Items/DivinationCards/DivinationCardBrothersGift',  -- Brother's Gift, t0
    'Metadata/Items/DivinationCards/DivinationCardMawrBlaidd',  -- Mawr Blaidd, t2
    'Metadata/Items/DivinationCards/DivinationCardOutfoxed',  -- Outfoxed, t0
    'Metadata/Items/DivinationCards/DivinationCardRemembrance',  -- Remembrance, t2
    'Metadata/Items/DivinationCards/DivinationCardTheLake'  -- The Lake, t2
);

UPDATE vaalforged_card_tiers SET tier = 't2' WHERE item_id IN (
    'Metadata/Items/DivinationCards/DivinationCardCallToTheFirstOnes',  -- Call to the First Ones, t4
    'Metadata/Items/DivinationCards/DivinationCardDivineBeauty',  -- Divine Beauty, t1
    'Metadata/Items/DivinationCards/DivinationCardEnergySword',  -- Energy Sword, t1
    'Metadata/Items/DivinationCards/DivinationCardFathersLove',  -- Father's Love, t0
    'Metadata/Items/DivinationCards/DivinationCardHome',  -- Home, t1
    'Metadata/Items/DivinationCards/DivinationCardLuckyBastion',  -- Lucky Bastion, t1
    'Metadata/Items/DivinationCards/DivinationCardMonochrome',  -- Monochrome, t1
    'Metadata/Items/DivinationCards/DivinationCardOneLastScore',  -- One Last Score, t0
    'Metadata/Items/DivinationCards/DivinationCardPeacefulMoments',  -- Peaceful Moments, t1
    'Metadata/Items/DivinationCards/DivinationCardPearlsBeforeSwine',  -- Pearls Before Swine, t1
    'Metadata/Items/DivinationCards/DivinationCardRebirth',  -- Rebirth, t3
    'Metadata/Items/DivinationCards/DivinationCardTheChosen',  -- The Chosen, t0
    'Metadata/Items/DivinationCards/DivinationCardTheCursedKing',  -- The Cursed King, t5
    'Metadata/Items/DivinationCards/DivinationCardTheDragonsHeart',  -- The Dragon's Heart, t1
    'Metadata/Items/DivinationCards/DivinationCardTheEndlessDarkness',  -- The Endless Darkness, t0
    'Metadata/Items/DivinationCards/DivinationCardTheForgottenTreasure',  -- The Forgotten Treasure, t3
    'Metadata/Items/DivinationCards/DivinationCardTheMayor',  -- The Mayor, t0
    'Metadata/Items/DivinationCards/DivinationCardTheNurse',  -- The Nurse, t1
    'Metadata/Items/DivinationCards/DivinationCardThePriceOfLoyalty',  -- The Price of Loyalty, t1
    'Metadata/Items/DivinationCards/DivinationCardTheSamuraisEye',  -- The Samurai's Eye, t1
    'Metadata/Items/DivinationCards/DivinationCardTheSephirot',  -- The Sephirot, t1
    'Metadata/Items/DivinationCards/DivinationCardTheStrategist',  -- The Strategist, t3
    'Metadata/Items/DivinationCards/DivinationCardWealthAndPower'  -- Wealth and Power, t1
);

UPDATE vaalforged_card_tiers SET tier = 't3' WHERE item_id IN (
    'Metadata/Items/DivinationCards/DivinationCardAMothersPartingGift',  -- A Mother's Parting Gift, t5
    'Metadata/Items/DivinationCards/DivinationCardAliviasGrace',  -- Alivia's Grace, t5
    'Metadata/Items/DivinationCards/DivinationCardAssassinsGift',  -- Assassin's Gift, t2
    'Metadata/Items/DivinationCards/DivinationCardAtzirisArsenal',  -- Atziri's Arsenal, t4
    'Metadata/Items/DivinationCards/DivinationCardAvianPursuit',  -- Avian Pursuit, t2
    'Metadata/Items/DivinationCards/DivinationCardAzyransReward',  -- Azyran's Reward, t2
    'Metadata/Items/DivinationCards/DivinationCardBrotherhoodInExile',  -- Brotherhood in Exile, t2
    'Metadata/Items/DivinationCards/DivinationCardCostlyCurio',  -- Costly Curio, t4
    'Metadata/Items/DivinationCards/DivinationCardDeathlyDesigns',  -- Deathly Designs, t4
    'Metadata/Items/DivinationCards/DivinationCardDoryanisEpiphany',  -- Doryani's Epiphany, t2
    'Metadata/Items/DivinationCards/DivinationCardEtchedInBlood',  -- Etched in Blood, t4
    'Metadata/Items/DivinationCards/DivinationCardForbiddenPower',  -- Forbidden Power, t5
    'Metadata/Items/DivinationCards/DivinationCardGiftOfAsenath',  -- Gift of Asenath, t4
    'Metadata/Items/DivinationCards/DivinationCardHauntingShadows',  -- Haunting Shadows, t4
    'Metadata/Items/DivinationCards/DivinationCardLachrymalNecrosis',  -- Lachrymal Necrosis, t2
    'Metadata/Items/DivinationCards/DivinationCardLeftToFate',  -- Left to Fate, t4
    'Metadata/Items/DivinationCards/DivinationCardLightAndTruth',  -- Light and Truth, t4
    'Metadata/Items/DivinationCards/DivinationCardLonelyWarrior',  -- Lonely Warrior, t0
    'Metadata/Items/DivinationCards/DivinationCardMatryoshka',  -- Matryoshka, t2
    'Metadata/Items/DivinationCards/DivinationCardMiseryInDarkness',  -- Misery in Darkness, t2
    'Metadata/Items/DivinationCards/DivinationCardSomethingDark',  -- Something Dark, t2
    'Metadata/Items/DivinationCards/DivinationCardTerribleSecretOfSpace',  -- Terrible Secret of Space, t2
    'Metadata/Items/DivinationCards/DivinationCardTheArtist',  -- The Artist, t2
    'Metadata/Items/DivinationCards/DivinationCardTheBetrayal',  -- The Betrayal, t4
    'Metadata/Items/DivinationCards/DivinationCardTheBitterBlossom',  -- The Bitter Blossom, t2
    'Metadata/Items/DivinationCards/DivinationCardTheBlessingOfMoosh',  -- The Blessing of Moosh, t4
    'Metadata/Items/DivinationCards/DivinationCardTheDapperProdigy',  -- The Dapper Prodigy, t4
    'Metadata/Items/DivinationCards/DivinationCardTheEasyStroll',  -- The Easy Stroll, t4
    'Metadata/Items/DivinationCards/DivinationCardTheEnlightened',  -- The Enlightened, t2
    'Metadata/Items/DivinationCards/DivinationCardTheEyeOfTheDragon',  -- The Eye of the Dragon, t2
    'Metadata/Items/DivinationCards/DivinationCardTheFletcher',  -- The Fletcher, t5
    'Metadata/Items/DivinationCards/DivinationCardTheFormlessSea',  -- The Formless Sea, t2
    'Metadata/Items/DivinationCards/DivinationCardTheForsaken',  -- The Forsaken, t5
    'Metadata/Items/DivinationCards/DivinationCardTheGreatestIntentions',  -- The Greatest Intentions, t2
    'Metadata/Items/DivinationCards/DivinationCardTheHeroicShot',  -- The Heroic Shot, t2
    'Metadata/Items/DivinationCards/DivinationCardTheJourney',  -- The Journey, t1
    'Metadata/Items/DivinationCards/DivinationCardTheLastSupper',  -- The Last Supper, t2
    'Metadata/Items/DivinationCards/DivinationCardTheLongCon',  -- The Long Con, t2
    'Metadata/Items/DivinationCards/DivinationCardTheMadKing',  -- The Mad King, t2
    'Metadata/Items/DivinationCards/DivinationCardTheMagmaCrab',  -- The Magma Crab, t4
    'Metadata/Items/DivinationCards/DivinationCardTheMercenary',  -- The Mercenary, t4
    'Metadata/Items/DivinationCards/DivinationCardTheOldMan',  -- The Old Man, t2
    'Metadata/Items/DivinationCards/DivinationCardThePatient',  -- The Patient, t2
    'Metadata/Items/DivinationCards/DivinationCardThePrimordial',  -- The Primordial, t4
    'Metadata/Items/DivinationCards/DivinationCardThePrinceOfDarkness',  -- The Prince of Darkness, t2
    'Metadata/Items/DivinationCards/DivinationCardTheReturnOfTheRat',  -- The Return of the Rat, t5
    'Metadata/Items/DivinationCards/DivinationCardTheSummoner',  -- The Summoner, t5
    'Metadata/Items/DivinationCards/DivinationCardTheTrial',  -- The Trial, t5
    'Metadata/Items/DivinationCards/DivinationCardTheTwilightMoon',  -- The Twilight Moon, t4
    'Metadata/Items/DivinationCards/DivinationCardTheVast',  -- The Vast, t2
    'Metadata/Items/DivinationCards/DivinationCardTheWorldEater',  -- The World Eater, t2
    'Metadata/Items/DivinationCards/DivinationCardToxicTidings',  -- Toxic Tidings, t4
    'Metadata/Items/DivinationCards/DivinationCardTranquillity',  -- Tranquillity, t2
    'Metadata/Items/DivinationCards/DivinationCardUnchained',  -- Unchained, t4
    'Metadata/Items/DivinationCards/DivinationCardWintersEmbrace'  -- Winter's Embrace, t1
);

UPDATE vaalforged_card_tiers SET tier = 't4' WHERE item_id IN (
    'Metadata/Items/DivinationCards/DivinationCardADustyMemory',  -- A Dusty Memory, t3
    'Metadata/Items/DivinationCards/DivinationCardArroganceOfTheVaal',  -- Arrogance of the Vaal, t3
    'Metadata/Items/DivinationCards/DivinationCardAudacity',  -- Audacity, t5
    'Metadata/Items/DivinationCards/DivinationCardBrushPaintAndPalette',  -- Brush, Paint and Palette, t3
    'Metadata/Items/DivinationCards/DivinationCardChaoticDisposition',  -- Chaotic Disposition, t3
    'Metadata/Items/DivinationCards/DivinationCardDarkTemptation',  -- Dark Temptation, t5
    'Metadata/Items/DivinationCards/DivinationCardDiallasSubjugation',  -- Dialla's Subjugation, t3
    'Metadata/Items/DivinationCards/DivinationCardEchoesOfLove',  -- Echoes of Love, t5
    'Metadata/Items/DivinationCards/DivinationCardGemcuttersMercy',  -- Gemcutter's Mercy, t3
    'Metadata/Items/DivinationCards/DivinationCardHuntersReward',  -- Hunter's Reward, t3
    'Metadata/Items/DivinationCards/DivinationCardLingeringRemnants',  -- Lingering Remnants, t3
    'Metadata/Items/DivinationCards/DivinationCardRecklessAmbition',  -- Reckless Ambition, t3
    'Metadata/Items/DivinationCards/DivinationCardTheAstromancer',  -- The Astromancer, t2
    'Metadata/Items/DivinationCards/DivinationCardTheAvenger',  -- The Avenger, t5
    'Metadata/Items/DivinationCards/DivinationCardTheBones',  -- The Bones, t3
    'Metadata/Items/DivinationCards/DivinationCardTheBreach',  -- The Breach, t3
    'Metadata/Items/DivinationCards/DivinationCardTheCalling',  -- The Calling, t5
    'Metadata/Items/DivinationCards/DivinationCardTheCatch',  -- The Catch, t3
    'Metadata/Items/DivinationCards/DivinationCardTheCelestialStone',  -- The Celestial Stone, t3
    'Metadata/Items/DivinationCards/DivinationCardTheDeceiver',  -- The Deceiver, t5
    'Metadata/Items/DivinationCards/DivinationCardTheDemoness',  -- The Demoness, t5
    'Metadata/Items/DivinationCards/DivinationCardTheDreamer',  -- The Dreamer, t3
    'Metadata/Items/DivinationCards/DivinationCardTheExplorer',  -- The Explorer, t5
    'Metadata/Items/DivinationCards/DivinationCardTheFishmonger',  -- The Fishmonger, t3
    'Metadata/Items/DivinationCards/DivinationCardTheFoxInTheBrambles',  -- The Fox in the Brambles, t5
    'Metadata/Items/DivinationCards/DivinationCardTheGoldenEra',  -- The Golden Era, t5
    'Metadata/Items/DivinationCards/DivinationCardTheInsatiable',  -- The Insatiable, t5
    'Metadata/Items/DivinationCards/DivinationCardTheLastLaugh',  -- The Last Laugh, t3
    'Metadata/Items/DivinationCards/DivinationCardTheLifeThief',  -- The Life Thief, t3
    'Metadata/Items/DivinationCards/DivinationCardThePolymath',  -- The Polymath, t3
    'Metadata/Items/DivinationCards/DivinationCardThePriceOfPrescience',  -- The Price of Prescience, t3
    'Metadata/Items/DivinationCards/DivinationCardTheQueen',  -- The Queen, t3
    'Metadata/Items/DivinationCards/DivinationCardTheShepherdsSandals',  -- The Shepherd's Sandals, t3
    'Metadata/Items/DivinationCards/DivinationCardTheShortcut',  -- The Shortcut, t3
    'Metadata/Items/DivinationCards/DivinationCardTheSun',  -- The Sun, t5
    'Metadata/Items/DivinationCards/DivinationCardTheUndaunted',  -- The Undaunted, t3
    'Metadata/Items/DivinationCards/DivinationCardTheWarden',  -- The Warden, t5
    'Metadata/Items/DivinationCards/DivinationCardTheWind',  -- The Wind, t5
    'Metadata/Items/DivinationCards/DivinationCardTurnTheOtherCheek',  -- Turn the Other Cheek, t5
    'Metadata/Items/DivinationCards/DivinationCardUndergroundForest',  -- Underground Forest, t3
    'Metadata/Items/DivinationCards/DivinationCardVanity',  -- Vanity, t3
    'Metadata/Items/DivinationCards/DivinationCardVolatilePower',  -- Volatile Power, t5
    'Metadata/Items/DivinationCards/DivinationCardWhenCurrentsBlaze',  -- When Currents Blaze, t3
    'Metadata/Items/DivinationCards/DivinationCardWhoAsked'  -- Who Asked, t3
);

UPDATE vaalforged_card_tiers SET tier = 't5' WHERE item_id IN (
    'Metadata/Items/DivinationCards/DivinationCardAstralProtection',  -- Astral Protection, t4
    'Metadata/Items/DivinationCards/DivinationCardDoedresMadness',  -- Doedre's Madness, t4
    'Metadata/Items/DivinationCards/DivinationCardGemcuttersPromise',  -- Gemcutter's Promise, t4
    'Metadata/Items/DivinationCards/DivinationCardGiftOfTheGemlingQueen',  -- Gift of the Gemling Queen, t4
    'Metadata/Items/DivinationCards/DivinationCardJackInTheBox',  -- Jack in the Box, t4
    'Metadata/Items/DivinationCards/DivinationCardMercilessArmament',  -- Merciless Armament, t4
    'Metadata/Items/DivinationCards/DivinationCardRainOfChaos',  -- Rain of Chaos, t4
    'Metadata/Items/DivinationCards/DivinationCardRunicLuck',  -- Runic Luck, t4
    'Metadata/Items/DivinationCards/DivinationCardTheBattleBorn',  -- The Battle Born, t4
    'Metadata/Items/DivinationCards/DivinationCardTheDoppelganger',  -- The Doppelganger, t4
    'Metadata/Items/DivinationCards/DivinationCardTheFox',  -- The Fox, t4
    'Metadata/Items/DivinationCards/DivinationCardTheGambler',  -- The Gambler, t4
    'Metadata/Items/DivinationCards/DivinationCardTheHoarder',  -- The Hoarder, t4
    'Metadata/Items/DivinationCards/DivinationCardTheInventor',  -- The Inventor, t4
    'Metadata/Items/DivinationCards/DivinationCardTheSparkAndTheFlame',  -- The Spark and the Flame, t4
    'Metadata/Items/DivinationCards/DivinationCardTheStormcaller',  -- The Stormcaller, t4
    'Metadata/Items/DivinationCards/DivinationCardThreeFacesInTheDark',  -- Three Faces in the Dark, t4
    'Metadata/Items/DivinationCards/DivinationCardTimeLostRelic'  -- Time-Lost Relic, t4
);
