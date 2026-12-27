// Verifies the shared _Pagination component markup, accessibility attributes, styles, and rollout across views.
// Usage, from the repository folder: node tests/js/pagination.test.js
"use strict";
const fs = require("fs");
const path = require("path");
const web = path.resolve(__dirname, "../../src/StrayPetsAdoption.Web");
const read = rel => fs.readFileSync(path.join(web, rel), "utf8");

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };

const partial = read("Views/Shared/_Pagination.cshtml");
const model = read("ViewModels/Shared/PaginationModel.cs");
const themeCss = read("wwwroot/css/theme.css");

check("partial has nav aria-label", /<nav[^>]*aria-label="@Model\.AriaLabel"/.test(partial));
check("partial marks current page with aria-current", /aria-current="page"/.test(partial));
check("partial adds rel=prev and rel=next", partial.includes('rel="prev"') && partial.includes('rel="next"'));
check("partial keeps disabled Previous/Next spans with aria-disabled", (partial.match(/aria-disabled="true"/g) || []).length === 2);
check("partial hides ellipsis from screen readers", /fe-page-ellipsis" aria-hidden="true"/.test(partial));
check("partial includes mobile compact status", partial.includes("fe-page-mobile-status"));
check("model delegates page window to PageWindow.For", model.includes("PageWindow.For(PageNumber, TotalPages)"));
check("model guards range calculation by PageSize > 0", model.includes("results.PageSize > 0"));

const viewsUsingSharedPagination = [
    "Views/Pets/Index.cshtml",
    "Views/HappyTails/Index.cshtml",
    "Views/SavedPets/Index.cshtml",
    "Views/Messages/Index.cshtml",
    "Areas/Admin/Views/Shared/_Pager.cshtml",
    "Areas/Admin/Views/Listings/Review.cshtml",
    "Areas/Admin/Views/Reports/Index.cshtml",
    "Areas/Admin/Views/HappyTails/Index.cshtml",
];
for (const rel of viewsUsingSharedPagination) {
    const content = read(rel);
    check(`${rel} uses shared _Pagination partial`, /<partial name="(~\/Views\/Shared\/)?_Pagination(\.cshtml)?"/.test(content));
}

check("theme.css styles .fe-pagination", themeCss.includes(".fe-pagination {"));
check("theme.css styles active pill state", themeCss.includes(".fe-page-item.is-active .fe-page-link"));
check("theme.css collapses numbered items on small screens", /\.fe-page-number,\s*\.fe-page-ellipsis\s*\{\s*display:\s*none;/.test(themeCss));
check("theme.css aligns Bootstrap .pagination pills", themeCss.includes(".pagination .page-link {"));

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
