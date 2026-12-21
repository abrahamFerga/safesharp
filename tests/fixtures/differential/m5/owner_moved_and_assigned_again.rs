#![allow(unused, non_snake_case)]
struct Box { Value: i32 }
fn Take(b: Box) -> i32 { b.Value }
fn main() {
    let mut a = Box { Value: 1 };
    let mut sum = Take(a);
    a = Box { Value: 2 };
    sum = sum * 10 + Take(a);
    for i in 3..6 {
        a = Box { Value: i };
        if i == 4 { continue; }
        sum = sum * 10 + Take(a);
    }
    println!("{}", sum);
    std::process::exit(sum % 100);
}
