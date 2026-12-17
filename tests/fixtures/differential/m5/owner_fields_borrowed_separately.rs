#![allow(unused, non_snake_case)]
struct Inner { X: i32, Y: i32 }
struct Outer { Left: Inner, Right: Inner, Plain: i32 }
fn Swap(a: &mut i32, b: &mut i32) { let t = *a; *a = *b; *b = t; }
fn Mix(a: &mut Inner, b: &Inner, c: &mut i32) { a.X += b.Y + *c; *c = b.X; }
fn main() {
    let mut o = Outer { Left: Inner { X: 1, Y: 2 }, Right: Inner { X: 1, Y: 2 }, Plain: 5 };
    Swap(&mut o.Left.X, &mut o.Left.Y);
    Swap(&mut o.Left.X, &mut o.Plain);
    Mix(&mut o.Left, &o.Right, &mut o.Plain);
    let x = &mut o.Right.X;
    *x = o.Right.Y + o.Left.X + o.Plain;
    o.Right.Y = *x;
    std::process::exit(o.Right.Y);
}
