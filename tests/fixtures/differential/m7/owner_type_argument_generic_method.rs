#![allow(unused, non_snake_case)]
struct Person { Age: i32 }
fn person(age: i32) -> Box<Person> { Box::new(Person { Age: age }) }
fn Same<T>(x: T) -> T { x }
fn Choose<T>(first: T, second: T, takeFirst: bool) -> T {
    let unused = if takeFirst { second } else { first };
    if Made::<T>(takeFirst) { Same(unused) } else { unused }
}
fn Made<T>(result: bool) -> bool { println!("{}", if result { "yes" } else { "no" }); result }
fn OrNothing<T>(x: T, keep: bool) -> Option<T> { if keep { return Some(x); } None }
fn Swap<T>(x: &mut Option<T>, y: &mut Option<T>) { let t = x.take(); *x = y.take(); *y = t; }
fn Replace<T>(target: &mut T, value: T) { *target = value; }
fn Run() -> i32 {
    let mut a = Same(person(1));
    a = Same::<Box<Person>>(Same(a));
    println!("{}", a.Age);
    let b = Choose(a, person(2), true);
    println!("{}", b.Age);
    println!("{}", Choose(3, 4, true));
    let none = OrNothing(b, false);
    println!("{}", none.is_none());
    let mut x = Some(person(5));
    let mut y = None;
    Swap(&mut x, &mut y);
    println!("{}", x.is_none());
    let mut i = Some(6);
    let mut j = Some(7);
    Swap(&mut i, &mut j);
    println!("{}", i.unwrap() * 10 + j.unwrap());
    let mut c = person(8);
    Replace(&mut c, person(9));
    let mut i = i.unwrap();
    Replace(&mut i, c.Age);
    return i + y.unwrap().Age;
}
fn main() { std::process::exit(Run()); }
