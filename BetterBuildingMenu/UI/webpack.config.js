const path = require("path");
const MOD = require("./mod.json");
const MiniCssExtractPlugin = require("mini-css-extract-plugin");
const { CSSPresencePlugin } = require("./tools/css-presence");
const TerserPlugin = require("terser-webpack-plugin");
const gray = (text) => `\x1b[90m${text}\x1b[0m`;

const CSII_USERDATAPATH = process.env.CSII_USERDATAPATH;
const OUTPUT_DIR = process.env.CSII_UI_OUTPUT_DIR
  ? path.resolve(process.env.CSII_UI_OUTPUT_DIR)
  : CSII_USERDATAPATH
    ? path.join(CSII_USERDATAPATH, "Mods", MOD.id)
    : path.resolve(__dirname, "build");
// Webpack's images, and only webpack's: output.clean clears this folder alone.
const IMAGES_DIR = "images/BetterBuildingMenu/";

const banner = `
 * Cities: Skylines II UI Module
 *
 * Id: ${MOD.id}
 * Author: ${MOD.author}
 * Version: ${MOD.version}
 * Dependencies: ${MOD.dependencies.join(",")}
`;

// `npm run dev` builds for development: unminified, with inline source maps
// the Cohtml debugger can read. Everything else builds for release.
module.exports = (env, argv) => {
  const production = argv.mode !== "development";

  return {
    mode: production ? "production" : "development",
    devtool: production ? false : "inline-source-map",
    stats: "none",
    entry: {
      [MOD.id]: "./src/index.tsx",
    },
    externalsType: "window",
    externals: {
      react: "React",
      "react-dom": "ReactDOM",
      "cs2/modding": "cs2/modding",
      "cs2/api": "cs2/api",
      "cs2/bindings": "cs2/bindings",
      "cs2/l10n": "cs2/l10n",
      "cs2/ui": "cs2/ui",
      "cs2/input": "cs2/input",
      "cs2/utils": "cs2/utils",
      "cohtml/cohtml": "cohtml/cohtml",
    },
    module: {
      rules: [
        {
          test: /\.tsx?$/,
          use: "ts-loader",
          exclude: /node_modules/,
        },
        {
          test: /\.s?css$/,
          include: path.join(__dirname, "src"),
          use: [
            MiniCssExtractPlugin.loader,
            {
              loader: "css-loader",
              options: {
                url: true,
                importLoaders: 1,
                modules: {
                  auto: true,
                  exportLocalsConvention: "camelCase",
                  localIdentName: "[local]_[hash:base64:3]",
                  // Every UI mod's classes share one document. The hash covers the file's
                  // path and the class name, so a sibling mod built from the same template
                  // would draw identical names; the salt makes ours ours.
                  localIdentHashSalt: "BetterBuildingMenu",
                },
              },
            },
            "sass-loader",
          ],
        },
        {
          test: /\.(png|jpe?g|gif|svg)$/i,
          type: "asset/resource",
          generator: {
            // Under our own folder: every UI mod shares the coui://ui-mods host, and
            // upstream Find It ships files of the same names (findit_lock.svg differs).
            filename: `${IMAGES_DIR}[name][ext][query]`,
          },
        },
      ],
    },
    resolve: {
      extensions: [".tsx", ".ts", ".js"],
      modules: ["node_modules", path.join(__dirname, "src")],
    },
    output: {
      path: path.resolve(__dirname, OUTPUT_DIR),
      library: {
        type: "module",
      },
      publicPath: `coui://ui-mods/`,
      // Clear images an older build wrote and this one no longer emits:
      // build.sh package ships images/ whole. Only webpack's own folder,
      // since OUTPUT_DIR can be the game's Mods/<id>, which also holds the
      // DLL and the runtime-hosted images of Resources/Images.
      clean: {
        keep: (asset) => !asset.startsWith(IMAGES_DIR),
      },
    },
    optimization: {
      minimize: production,
      minimizer: [
        new TerserPlugin({
          extractComments: {
            banner: () => banner,
          },
        }),
      ],
    },
    experiments: {
      outputModule: true,
    },
    plugins: [
      new MiniCssExtractPlugin(),
      new CSSPresencePlugin(),
      {
        apply(compiler) {
          let runCount = 0;
          compiler.hooks.done.tap("AfterDonePlugin", (stats) => {
            console.log(stats.toString({ colors: true }));
            console.log(`\n🔨 ${!runCount++ ? "Built" : "Updated"} ${MOD.id}`);
            console.log("   " + gray(OUTPUT_DIR) + "\n");
          });
        },
      },
    ],
  };
};
