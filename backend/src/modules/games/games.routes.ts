import { Router } from "express";
import { asyncHandler } from "../../utils/asyncHandler.js";
import { getGame, getGames } from "./games.controller.js";

export const gamesRouter = Router();

gamesRouter.get("/", asyncHandler(getGames));
gamesRouter.get("/:slug", asyncHandler(getGame));
