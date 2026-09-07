import { Router } from "express";
import { asyncHandler } from "../../utils/asyncHandler.js";
import { getGenres } from "./genres.controller.js";

export const genresRouter = Router();

genresRouter.get("/", asyncHandler(getGenres));
